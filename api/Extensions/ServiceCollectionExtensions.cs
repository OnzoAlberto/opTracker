using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using OpTracker.Api.Persistence;
using OpTracker.Api.Middleware;
using OpTracker.Api.Services;

namespace OpTracker.Api.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>nome della policy per le operazioni costose (servizi esterni, riscrittura del catalogo)</summary>
    public const string HeavyPolicy = "heavy";
    public const string ReportsPolicy = "reports";

    public static IServiceCollection AddOpTracker(this IServiceCollection services, ConfigurationManager config, ConfigureWebHostBuilder web)
    {
        // accetta solo richieste destinate a localhost (difesa da DNS rebinding); per l'hosting: Security:AllowedHosts
        config["AllowedHosts"] = config["Security:AllowedHosts"] ?? "localhost;127.0.0.1";

        web.ConfigureKestrel(o =>
        {
            o.AddServerHeader = false;
            o.Limits.MaxRequestBodySize = 1_000_000; // 1 MB; l'import del catalogo ha un limite più alto
            o.Limits.MaxRequestHeadersTotalSize = 16_384;
            o.Limits.MaxConcurrentConnections = 500;
            o.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
        });

        // dietro un proxy (Render): usa l'IP reale per i limiti e riconosce https; solo se Security:BehindProxy=true
        if (config.GetValue<bool>("Security:BehindProxy"))
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                o.KnownNetworks.Clear();
                o.KnownProxies.Clear();
            });

        services.AddControllers(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
        services.AddHttpClient();
        services.ConfigureHttpClientDefaults(b => b.ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(30)));

        services.AddSingleton<Db>();
        services.AddSingleton<AuthService>();
        services.AddSingleton<TopDecksSource>();
        services.AddSingleton<TopService>();
        services.AddSingleton<CardTraderService>();
        services.AddSingleton<CatalogImportService>();
        services.AddHostedService<PriceAutoSync>();
        services.AddHostedService<MemoryJanitor>();
        services.AddHostedService<TopWarmup>();

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // per IP: chi ha un token ha un limite largo, chi non lo ha (ospiti, bot) uno stretto; le risposte costose (catalogo, pagine dei set) uno ancora più stretto
            o.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                    RateLimitPartition.GetFixedWindowLimiter((ctx.Connection.RemoteIpAddress?.ToString() ?? "local") + (HasToken(ctx) ? "|auth" : "|anon"),
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = HasToken(ctx) ? 1200 : 300, Window = TimeSpan.FromMinutes(1) })),
                PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                    IsCostly(ctx.Request.Path)
                        ? RateLimitPartition.GetFixedWindowLimiter("costly|" + (ctx.Connection.RemoteIpAddress?.ToString() ?? "local"),
                            _ => new FixedWindowRateLimiterOptions { PermitLimit = 40, Window = TimeSpan.FromMinutes(1) })
                        : RateLimitPartition.GetNoLimiter("none")));
            // le segnalazioni le può inviare anche chi non ha un account: pochi invii per indirizzo
            o.AddPolicy(ReportsPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter("reports|" + (ctx.Connection.RemoteIpAddress?.ToString() ?? "local"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(10) }));
            o.AddFixedWindowLimiter(HeavyPolicy, x => { x.PermitLimit = 6; x.Window = TimeSpan.FromMinutes(1); });
        });
        return services;
    }

    private static bool HasToken(HttpContext ctx) => ctx.Request.Headers.Authorization.Count > 0;

    /// <summary>risposte che costano CPU o banda: catalogo completo, pagine dei set, sitemap</summary>
    public static bool IsCostly(PathString p) =>
        p.StartsWithSegments("/sets") || p.StartsWithSegments("/cards") || p.StartsWithSegments("/leaders") || p.StartsWithSegments("/api/catalog") && !p.StartsWithSegments("/api/catalog/import") || p.Equals("/sitemap-sets.xml", StringComparison.OrdinalIgnoreCase) || p.Equals("/sitemap-cards.xml", StringComparison.OrdinalIgnoreCase);

    /// <summary>ordine dei middleware: errori → limiti → intestazioni → autenticazione</summary>
    public static WebApplication UseOpTracker(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("Security:BehindProxy")) app.UseForwardedHeaders();
        app.UseExceptionHandler(e => e.Run(async ctx =>
        {
            // richieste non valide del client (es. corpo troppo grande: 413) mantengono il loro codice; il resto è un errore interno
            var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
            if (ex is BadHttpRequestException bad)
            {
                ctx.Response.StatusCode = bad.StatusCode;
                await ctx.Response.WriteAsJsonAsync(new { title = "Invalid request", detail = bad.StatusCode == 413 ? "Data too large." : "Invalid request." });
                return;
            }
            ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await ctx.Response.WriteAsJsonAsync(new { title = "Internal error", detail = "Internal server error. Check the API terminal." });
        }));
        app.UseRateLimiter();
        app.UseMiddleware<SecurityHeadersMiddleware>();

        // collega subito il database e stampa l'esito
        app.Services.GetRequiredService<Db>();
        var auth = app.Services.GetRequiredService<AuthService>();
        Console.WriteLine(auth.Enabled
            ? $"[auth] login enabled (Supabase){(string.IsNullOrEmpty(auth.OwnerEmail) ? ", no administrator: set Security__OwnerEmail" : "")}"
            : "[auth] login NOT enabled: local single-user mode");

        app.UseMiddleware<ApiAuthMiddleware>();
        return app;
    }
}

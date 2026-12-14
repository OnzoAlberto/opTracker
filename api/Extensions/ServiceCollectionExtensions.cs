using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;
using OpTracker.Api.Persistence;
using OpTracker.Api.Middleware;
using OpTracker.Api.Services;

namespace OpTracker.Api.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>nome della policy per le operazioni costose (servizi esterni, riscrittura del catalogo)</summary>
    public const string HeavyPolicy = "heavy";

    public static IServiceCollection AddOpTracker(this IServiceCollection services, ConfigurationManager config, ConfigureWebHostBuilder web)
    {
        // accetta solo richieste destinate a localhost (difesa da DNS rebinding); per l'hosting: Security:AllowedHosts
        config["AllowedHosts"] = config["Security:AllowedHosts"] ?? "localhost;127.0.0.1";

        web.ConfigureKestrel(o =>
        {
            o.AddServerHeader = false;
            o.Limits.MaxRequestBodySize = 1_000_000; // 1 MB; l'import del catalogo ha un limite più alto
            o.Limits.MaxRequestHeadersTotalSize = 16_384;
            o.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
        });

        services.AddControllers(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
        services.AddHttpClient();
        services.ConfigureHttpClientDefaults(b => b.ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(30)));

        services.AddSingleton<Db>();
        services.AddSingleton<AuthService>();
        services.AddSingleton<TopService>();
        services.AddSingleton<CardTraderService>();
        services.AddSingleton<CatalogImportService>();

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "local",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 1200, Window = TimeSpan.FromMinutes(1) }));
            o.AddFixedWindowLimiter(HeavyPolicy, x => { x.PermitLimit = 6; x.Window = TimeSpan.FromMinutes(1); });
        });
        return services;
    }

    /// <summary>ordine dei middleware: errori → limiti → intestazioni → autenticazione</summary>
    public static WebApplication UseOpTracker(this WebApplication app)
    {
        app.UseExceptionHandler(e => e.Run(async ctx =>
        {
            // richieste non valide del client (es. corpo troppo grande: 413) mantengono il loro codice; il resto è un errore interno
            var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
            if (ex is BadHttpRequestException bad)
            {
                ctx.Response.StatusCode = bad.StatusCode;
                await ctx.Response.WriteAsJsonAsync(new { title = "Richiesta non valida", detail = bad.StatusCode == 413 ? "Dati troppo grandi." : "Richiesta non valida." });
                return;
            }
            ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await ctx.Response.WriteAsJsonAsync(new { title = "Errore interno", detail = "Errore interno del server. Controlla il terminale dell'API." });
        }));
        app.UseRateLimiter();
        app.UseMiddleware<SecurityHeadersMiddleware>();

        // collega subito il database e stampa l'esito
        app.Services.GetRequiredService<Db>();
        var auth = app.Services.GetRequiredService<AuthService>();
        Console.WriteLine(auth.Enabled
            ? $"[auth] login attivo (Supabase){(string.IsNullOrEmpty(auth.OwnerEmail) ? ", nessun amministratore: imposta Security__OwnerEmail" : "")}"
            : "[auth] login NON attivo: modalità locale a utente singolo");

        app.UseMiddleware<ApiAuthMiddleware>();
        return app;
    }
}

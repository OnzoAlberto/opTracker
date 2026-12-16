using Microsoft.AspNetCore.Routing;

namespace OpTracker.Api.Extensions;

/// <summary>serve il frontend Angular compilato (cartella wwwroot) dallo stesso servizio dell'API; in locale la cartella non c'è e non fa nulla</summary>
public static class FrontendExtensions
{
    private static bool HasFrontend(WebApplication app) =>
        app.Environment.WebRootPath is { } root && File.Exists(Path.Combine(root, "index.html"));

    public static WebApplication UseFrontend(this WebApplication app)
    {
        if (!HasFrontend(app)) return app;
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            // i file con hash nel nome non cambiano mai; index.html va riletto a ogni visita
            OnPrepareResponse = ctx =>
            {
                var immutable = ctx.File.Name != "index.html" && System.Text.RegularExpressions.Regex.IsMatch(ctx.File.Name, @"-[A-Z0-9]{8}\.(js|css)$");
                ctx.Context.Response.Headers.CacheControl = immutable ? "public, max-age=31536000, immutable" : "no-cache";
            },
        });
        return app;
    }

    /// <summary>qualsiasi indirizzo che non è un file né un'API riporta all'app (le route /decks, /top… le gestisce il router Angular nel browser, quindi basta index.html)</summary>
    public static WebApplication MapFrontendFallback(this WebApplication app)
    {
        if (HasFrontend(app)) app.MapFallbackToFile("index.html").Add(b => ((RouteEndpointBuilder)b).Order = int.MaxValue);
        return app;
    }
}

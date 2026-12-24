namespace OpTracker.Api.Middleware;

/// <summary>intestazioni di sicurezza su ogni risposta; l'API è chiusa del tutto, il frontend può caricare solo i propri script</summary>
public class SecurityHeadersMiddleware
{
    public const string ApiPolicy = "default-src 'none'; frame-ancestors 'none'";

    /// <summary>il frontend: script propri più statistiche e CAPTCHA Cloudflare, stili inline (Angular), immagini delle carte da https, login Supabase</summary>
    public const string AppPolicy =
        "default-src 'self'; script-src 'self' https://static.cloudflareinsights.com https://challenges.cloudflare.com https://pagead2.googlesyndication.com https://partner.googleadservices.com https://tpc.googlesyndication.com https://www.googletagservices.com https://*.adtrafficquality.google 'wasm-unsafe-eval'; worker-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https:; " +
        "connect-src 'self' https://*.supabase.co https://cloudflareinsights.com https://pagead2.googlesyndication.com https://googleads.g.doubleclick.net https://*.adtrafficquality.google https://www.google.com; frame-src https://challenges.cloudflare.com https://googleads.g.doubleclick.net https://tpc.googlesyndication.com https://*.safeframe.googlesyndication.com https://*.doubleclick.net https://*.googlesyndication.com https://www.google.com https://*.adtrafficquality.google; font-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    private readonly RequestDelegate _next;
    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext ctx)
    {
        var h = ctx.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "no-referrer";
        h["Permissions-Policy"] = "camera=(self), microphone=(), geolocation=()";
        h["Content-Security-Policy"] = ctx.Request.Path.StartsWithSegments("/api") ? ApiPolicy : AppPolicy;
        if (ctx.Request.IsHttps) h["Strict-Transport-Security"] = "max-age=31536000";
        // l'API non va mai messa in cache; per i file del frontend decide FrontendExtensions
        if (ctx.Request.Path.StartsWithSegments("/api")) h["Cache-Control"] = "no-store";
        return _next(ctx);
    }
}

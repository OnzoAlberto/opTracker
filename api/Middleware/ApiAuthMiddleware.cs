using OpTracker.Api.Extensions;
using OpTracker.Api.Models;
using OpTracker.Api.Services;

namespace OpTracker.Api.Middleware;

/// <summary>
/// tutte le API richiedono un utente valido, tranne la configurazione pubblica del login e le letture dei dati condivisi
/// (catalogo senza prezzi, meta dei tornei), che gli ospiti senza account possono solo leggere.
/// </summary>
public class ApiAuthMiddleware
{
    /// <summary>identità degli ospiti: solo lettura dei dati condivisi, mai dati personali</summary>
    public const string GuestUid = "guest";

    private static readonly string[] PublicReads = { "/api/catalog", "/api/meta", "/api/top/meta", "/api/top/decks", "/api/top/card", "/api/events" };

    /// <summary>lettura di dati condivisi consentita senza account (il parametro refresh, che interroga un sito esterno, no)</summary>
    public static bool IsPublicRead(HttpRequest r) =>
        HttpMethods.IsGet(r.Method) && !r.Query.ContainsKey("refresh") && PublicReads.Any(p => r.Path.Equals(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>scrittura consentita anche senza account: solo l'invio di una segnalazione</summary>
    public static bool IsPublicWrite(HttpRequest r) =>
        HttpMethods.IsPost(r.Method) && r.Path.Equals("/api/reports", StringComparison.OrdinalIgnoreCase);

    private readonly RequestDelegate _next;
    private readonly AuthService _auth;

    public ApiAuthMiddleware(RequestDelegate next, AuthService auth)
    {
        _next = next;
        _auth = auth;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        var p = ctx.Request.Path;
        if (!p.StartsWithSegments("/api") || p.StartsWithSegments("/api/auth/config"))
        {
            await _next(ctx);
            return;
        }

        // hosting senza login configurato: tutto chiuso (mai la modalità locale, che è solo per il PC di casa)
        if (_auth.LockedDown)
        {
            ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await ctx.Response.WriteAsJsonAsync(new { title = "Unavailable", detail = "Login is not configured." });
            return;
        }

        // login spento: modalità locale a utente singolo
        if (!_auth.Enabled)
        {
            ctx.SetIdentity(new Identity(Persistence.Db.Local, null, true));
            await _next(ctx);
            return;
        }

        var h = ctx.Request.Headers.Authorization.ToString();
        var who = h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? await _auth.Validate(h[7..].Trim(), ctx.RequestAborted)
            : null;
        if (who == null && (IsPublicRead(ctx.Request) || IsPublicWrite(ctx.Request)))
        {
            ctx.SetIdentity(new Identity(GuestUid, null, false));
            await _next(ctx);
            return;
        }
        if (who == null)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { title = "Unauthorized", detail = "Login required." });
            return;
        }
        ctx.SetIdentity(who);
        await _next(ctx);
    }
}

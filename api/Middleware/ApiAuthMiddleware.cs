using OpTracker.Api.Extensions;
using OpTracker.Api.Models;
using OpTracker.Api.Services;

namespace OpTracker.Api.Middleware;

/// <summary>tutte le API richiedono un utente valido, tranne la configurazione pubblica del login</summary>
public class ApiAuthMiddleware
{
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
        if (who == null)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { title = "Non autorizzato", detail = "Accesso richiesto." });
            return;
        }
        ctx.SetIdentity(who);
        await _next(ctx);
    }
}

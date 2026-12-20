using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Extensions;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

[Route("api")]
public class AuthController : ApiControllerBase
{
    public AuthController(Db db, AuthService auth) : base(db, auth) { }

    /// <summary>configurazione pubblica del login (URL e chiave pubblica di Supabase, chiave pubblica del CAPTCHA)</summary>
    [HttpGet("auth/config")]
    public IActionResult Config() => Ok(new { enabled = Auth.Enabled, url = Auth.Url, anonKey = Auth.AnonKey, captchaSiteKey = Auth.CaptchaSiteKey });

    /// <summary>
    /// elimina l'account di chi chiama: prima i suoi dati, poi (se c'è la chiave di servizio) l'utente su Supabase.
    /// L'amministratore non può eliminarsi da qui.
    /// </summary>
    [HttpDelete("me")]
    public async Task<IActionResult> DeleteMe(CancellationToken ct)
    {
        if (!Auth.Enabled) return Bad("Account deletion needs the login to be enabled.");
        if (IsOwner) return Problem("The administrator account cannot be deleted here.", statusCode: StatusCodes.Status403Forbidden);
        var uid = HttpContext.Who().Uid;
        Db.DeleteUser(uid);
        var accountDeleted = await Auth.DeleteUser(uid, ct);
        Auth.Forget(uid);
        return Ok(new { dataDeleted = true, accountDeleted });
    }

    [HttpGet("me")]
    public IActionResult MeInfo() => Ok(new { email = HttpContext.Who().Email, owner = IsOwner, authEnabled = Auth.Enabled });
}

using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Extensions;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

[Route("api")]
public class AuthController : ApiControllerBase
{
    public AuthController(Db db, AuthService auth) : base(db, auth) { }

    /// <summary>configurazione pubblica del login (URL e chiave pubblica di Supabase)</summary>
    [HttpGet("auth/config")]
    public IActionResult Config() => Ok(new { enabled = Auth.Enabled, url = Auth.Url, anonKey = Auth.AnonKey });

    [HttpGet("me")]
    public IActionResult MeInfo() => Ok(new { email = HttpContext.Who().Email, owner = IsOwner, authEnabled = Auth.Enabled });
}

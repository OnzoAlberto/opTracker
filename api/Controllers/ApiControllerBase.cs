using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Middleware;
using OpTracker.Api.Persistence;
using OpTracker.Api.Extensions;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

/// <summary>base dei controller: accesso ai dati personali dell'utente e risposte di errore uniformi</summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected readonly Db Db;
    protected readonly AuthService Auth;

    protected ApiControllerBase(Db db, AuthService auth)
    {
        Db = db;
        Auth = auth;
    }

    /// <summary>collezione, wishlist, acquisti, snapshot e mazzi dell'utente della richiesta</summary>
    protected UserData Me => HttpContext.Me(Db, Auth);

    protected IActionResult Bad(string detail) => Problem(detail, statusCode: StatusCodes.Status400BadRequest);

    protected IActionResult AdminOnly() => Problem("This operation is restricted to the administrator.", statusCode: StatusCodes.Status403Forbidden);

    /// <summary>ospite senza account: vede solo i dati condivisi, senza prezzi</summary>
    protected bool IsGuest => HttpContext.Who().Uid == ApiAuthMiddleware.GuestUid;

    protected bool IsOwner => Auth.IsOwner(HttpContext.Who());
}

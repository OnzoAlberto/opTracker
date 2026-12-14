using OpTracker.Api.Persistence;
using OpTracker.Api.Models;
using OpTracker.Api.Services;

namespace OpTracker.Api.Extensions;

public static class HttpContextExtensions
{
    private const string Key = "who";

    public static void SetIdentity(this HttpContext c, Identity who) => c.Items[Key] = who;

    /// <summary>l'utente della richiesta (impostato dal middleware di autenticazione)</summary>
    public static Identity Who(this HttpContext c) => (Identity)c.Items[Key]!;

    /// <summary>i dati personali dell'utente della richiesta</summary>
    public static UserData Me(this HttpContext c, Db db, AuthService auth) => db.User(c.Who().Uid, auth.IsOwner(c.Who()));
}

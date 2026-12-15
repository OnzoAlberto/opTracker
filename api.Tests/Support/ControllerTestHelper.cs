using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using OpTracker.Api.Extensions;
using OpTracker.Api.Models;

namespace OpTracker.Api.Tests.Support;

public static class ControllerTestHelper
{
    private static readonly IServiceProvider Services =
        new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();

    /// <summary>dà al controller un HttpContext con l'utente indicato (come farebbe il middleware di autenticazione)</summary>
    public static T WithUser<T>(this T controller, Identity who) where T : ControllerBase
    {
        var ctx = new DefaultHttpContext { RequestServices = Services };
        ctx.SetIdentity(who);
        controller.ControllerContext = new ControllerContext { HttpContext = ctx };
        return controller;
    }

    public static int? StatusOf(this IActionResult result) => (result as IStatusCodeActionResult)?.StatusCode;
}

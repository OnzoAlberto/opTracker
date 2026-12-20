using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OpTracker.Api.Extensions;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>segnalazioni di problemi e idee: le può inviare chiunque (con limite di invii per indirizzo), le legge e le elimina solo l'amministratore</summary>
[Route("api/reports")]
public class ReportsController : ApiControllerBase
{
    public ReportsController(Db db, AuthService auth) : base(db, auth) { }

    [HttpPost]
    [EnableRateLimiting(ServiceCollectionExtensions.ReportsPolicy)]
    public IActionResult Send([FromBody] BugReport r)
    {
        if (Check.Report(r) is { } err) return Bad(err);
        Db.AddReport(r);
        return NoContent();
    }

    [HttpGet]
    public IActionResult List() => IsOwner ? Ok(Db.Reports()) : AdminOnly();

    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.ImageId(id)) return Bad("Invalid id.");
        return Db.DeleteReport(id) ? NoContent() : NotFound();
    }
}

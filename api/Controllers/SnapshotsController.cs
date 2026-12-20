using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>valore della collezione, un punto al giorno (grafico del portafoglio)</summary>
[Route("api/snapshots")]
public class SnapshotsController : ApiControllerBase
{
    public SnapshotsController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult Get() => Ok(Me.Snapshots());

    [HttpPut("{date}")]
    public IActionResult Upsert(string date, [FromBody] SnapshotRow s)
    {
        s.Date = date;
        if (Check.Snapshot(s) is { } err) return Bad(err);
        if (!Me.UpsertSnapshot(s)) return Bad("Limite di giorni raggiunto.");
        return NoContent();
    }
}

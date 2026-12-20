using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>registro delle aperture di buste dell'utente</summary>
[Route("api/openings")]
public class OpeningsController : ApiControllerBase
{
    private const int MaxOpenings = 2000;

    public OpeningsController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult Get() => Ok(Me.Openings());

    [HttpPut("{id}")]
    public IActionResult Upsert(string id, [FromBody] OpeningRow o)
    {
        o.Id = id;
        if (!Check.DeckId(id)) return Bad("Identificativo non valido.");
        if (Check.Opening(o) is { } err) return Bad(err);
        var list = Me.Openings();
        if (list.Count >= MaxOpenings && !list.Any(x => x.Id == id)) return Bad($"Troppe aperture registrate (max {MaxOpenings}).");
        Me.UpsertOpening(o);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        if (!Check.DeckId(id)) return Bad("Identificativo non valido.");
        Me.DeleteOpening(id);
        return NoContent();
    }
}

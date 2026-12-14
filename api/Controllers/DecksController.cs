using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

[Route("api/decks")]
public class DecksController : ApiControllerBase
{
    private const int MaxDecks = 500;

    public DecksController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult Get() => Ok(Me.Decks());

    [HttpPut("{id}")]
    public IActionResult Upsert(string id, [FromBody] DeckRow d)
    {
        d.Id = id;
        if (!Check.DeckId(id)) return Bad("Identificativo non valido.");
        if (Check.Deck(d) is { } err) return Bad(err);
        var decks = Me.Decks();
        if (decks.Count >= MaxDecks && !decks.Any(x => x.Id == id)) return Bad($"Troppi mazzi salvati (max {MaxDecks}).");
        Me.UpsertDeck(d);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        if (!Check.DeckId(id)) return Bad("Identificativo non valido.");
        Me.DeleteDeck(id);
        return NoContent();
    }
}

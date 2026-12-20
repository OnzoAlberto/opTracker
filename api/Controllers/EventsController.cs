using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>calendario: eventi inseriti a mano (lettura pubblica, modifica solo amministratore) e tornei grandi recenti dai dati di Egman</summary>
[Route("api/events")]
public class EventsController : ApiControllerBase
{
    private readonly TopService _top;

    public EventsController(Db db, AuthService auth, TopService top) : base(db, auth) => _top = top;

    [HttpGet]
    public async Task<IActionResult> List()
    {
        IReadOnlyList<object> recent;
        try { recent = await _top.RecentAsync(); } catch { recent = Array.Empty<object>(); }
        return Ok(new { events = Db.Events(), recent });
    }

    [HttpPost]
    public IActionResult Create([FromBody] CalendarEvent e)
    {
        if (!IsOwner) return AdminOnly();
        e.Id = "";
        if (Check.Event(e) is { } err) return Bad(err);
        Db.SaveEvent(e, out var id);
        return Ok(new { id });
    }

    /// <summary>aggiunge al calendario le uscite ufficiali note, senza duplicare quelle già presenti</summary>
    [HttpPost("import")]
    public IActionResult Import() => IsOwner ? Ok(new { added = Db.ImportEvents(ReleaseCalendar.Official) }) : AdminOnly();

    [HttpPut("{id}")]
    public IActionResult Update(string id, [FromBody] CalendarEvent e)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.ImageId(id)) return Bad("Invalid id.");
        e.Id = id;
        if (Check.Event(e) is { } err) return Bad(err);
        return Db.SaveEvent(e, out _) ? NoContent() : NotFound();
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.ImageId(id)) return Bad("Invalid id.");
        return Db.DeleteEvent(id) ? NoContent() : NotFound();
    }
}

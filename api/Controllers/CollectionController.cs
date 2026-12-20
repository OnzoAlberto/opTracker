using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

[Route("api/collection")]
public class CollectionController : ApiControllerBase
{
    public CollectionController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult Get() => Ok(Me.Collection());

    [HttpPut("{imageId}")]
    public IActionResult SetQty(string imageId, [FromBody] QtyBody body)
    {
        if (!Check.ImageId(imageId) || !Check.Qty(body.Qty)) return Bad("Dati non validi.");
        if (!Me.SetQty(imageId, body.Qty)) return Bad("Limite di carte raggiunto.");
        return NoContent();
    }

    /// <summary>sostituisce l'intera collezione (import da file)</summary>
    [HttpPost("import")]
    public IActionResult Import([FromBody] Dictionary<string, int> data)
    {
        if (data.Count > Check.MaxEntries || data.Any(kv => !Check.ImageId(kv.Key) || !Check.Qty(kv.Value))) return Bad("Dati non validi.");
        Me.ReplaceCollection(data);
        return NoContent();
    }
}

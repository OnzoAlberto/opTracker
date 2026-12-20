using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>prezzo di acquisto e data di ogni carta posseduta (portafoglio)</summary>
[Route("api/holdings")]
public class HoldingsController : ApiControllerBase
{
    public HoldingsController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult Get() => Ok(Me.Holdings());

    [HttpPut("{imageId}")]
    public IActionResult Set(string imageId, [FromBody] HoldingRow h)
    {
        if (!Check.ImageId(imageId)) return Bad("Dati non validi.");
        if (Check.Holding(h) is { } err) return Bad(err);
        if (!Me.SetHolding(imageId, h)) return Bad("Limite di carte raggiunto.");
        return NoContent();
    }

    /// <summary>aggiunge solo le carte che non hanno ancora un acquisto</summary>
    [HttpPost("bulk")]
    public IActionResult AddMissing([FromBody] Dictionary<string, HoldingRow> data)
    {
        if (data.Count > Check.MaxEntries || data.Any(kv => !Check.ImageId(kv.Key) || Check.Holding(kv.Value) != null)) return Bad("Dati non validi.");
        Me.AddHoldings(data);
        return NoContent();
    }
}

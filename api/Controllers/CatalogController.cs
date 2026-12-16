using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OpTracker.Api.Persistence;
using OpTracker.Api.Extensions;
using OpTracker.Api.Models;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

/// <summary>catalogo carte (condiviso); l'aggiornamento è riservato all'amministratore</summary>
[Route("api")]
public class CatalogController : ApiControllerBase
{
    private readonly CatalogImportService _import;

    public CatalogController(Db db, AuthService auth, CatalogImportService import) : base(db, auth) => _import = import;

    [HttpGet("catalog")]
    public IActionResult Get() => Ok(IsGuest ? Db.Catalog().Select(c => c.WithoutPrice()).ToList() : Db.Catalog());

    [HttpGet("meta")]
    public IActionResult Meta() => Ok(Db.Meta());

    [HttpPost("catalog/import")]
    [EnableRateLimiting(ServiceCollectionExtensions.HeavyPolicy)]
    public async Task<IActionResult> ImportFromApi()
    {
        if (!IsOwner) return AdminOnly();
        try
        {
            return Ok(await _import.ImportAsync());
        }
        catch (InvalidOperationException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("catalog/import-json")]
    [EnableRateLimiting(ServiceCollectionExtensions.HeavyPolicy)]
    [RequestSizeLimit(50_000_000)]
    public IActionResult ImportJson([FromBody] JsonElement items)
    {
        if (!IsOwner) return AdminOnly();
        var list = new List<CardRow>();
        if (items.ValueKind == JsonValueKind.Array)
            foreach (var e in items.EnumerateArray())
                if (e.ValueKind == JsonValueKind.Object) list.Add(CardRow.From(e));
        return Ok(new { count = Db.Merge(list) });
    }
}

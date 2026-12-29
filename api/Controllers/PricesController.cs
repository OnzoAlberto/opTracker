using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OpTracker.Api.Persistence;
using OpTracker.Api.Extensions;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

/// <summary>prezzi delle carte (condivisi); la sincronizzazione con CardTrader è riservata all'amministratore</summary>
[Route("api/prices")]
public class PricesController : ApiControllerBase
{
    private readonly CardTraderService _cardTrader;

    public PricesController(Db db, AuthService auth, CardTraderService cardTrader) : base(db, auth) => _cardTrader = cardTrader;

    [HttpGet]
    public IActionResult Get() => Ok(Db.Prices());

    [HttpGet("history")]
    public IActionResult History([FromQuery] string code = "") =>
        CardPages.IsCode(code) ? Ok(Db.PriceHistory(code)) : Bad("invalid code");

    /// <summary>prezzo di N giorni fa per le versioni cambiate da allora (serve a ordinare per crescita)</summary>
    [HttpGet("changes")]
    public IActionResult Changes([FromQuery] int days = 7) => Ok(new { days = Math.Clamp(days, 1, 365), since = Db.PriceChanges(days) });

    /// <summary>rapporto dell'ultima sincronizzazione con CardTrader (anomalie, blueprint senza codice, codici fuori catalogo)</summary>
    [HttpGet("audit")]
    public IActionResult Audit() => IsOwner ? Content(Db.LoadShared(CardTraderService.AuditKey) ?? "{}", "application/json") : AdminOnly();

    [HttpPost("cardtrader")]
    [EnableRateLimiting(ServiceCollectionExtensions.HeavyPolicy)]
    public async Task<IActionResult> SyncCardTrader()
    {
        if (!IsOwner) return AdminOnly();
        if (!_cardTrader.HasToken)
            return Bad("CardTrader token missing: set CardTrader:Token (api/appsettings.json or the CardTrader__Token environment variable) and restart the backend.");
        try
        {
            return Ok(await _cardTrader.SyncAsync());
        }
        catch (Exception ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }
}

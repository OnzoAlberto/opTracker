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

    [HttpPost("cardtrader")]
    [EnableRateLimiting(ServiceCollectionExtensions.HeavyPolicy)]
    public async Task<IActionResult> SyncCardTrader()
    {
        if (!IsOwner) return AdminOnly();
        if (!_cardTrader.HasToken)
            return Bad("Token CardTrader mancante: impostalo in CardTrader:Token (api/appsettings.json o variabile d'ambiente CardTrader__Token) e riavvia il backend.");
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

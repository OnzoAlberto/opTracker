using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

/// <summary>meta dei tornei (dati pubblici di Egman Deck Builder, in cache)</summary>
[Route("api/top")]
public class TopController : ApiControllerBase
{
    private readonly TopService _top;

    public TopController(Db db, AuthService auth, TopService top) : base(db, auth) => _top = top;

    [HttpGet("meta")]
    public async Task<IActionResult> Meta([FromQuery] string set = "", [FromQuery] string? size = null, [FromQuery] string? refresh = null)
    {
        var (data, err) = await _top.MetaAsync(set, size, refresh == "1");
        return data == null ? Problem(err, statusCode: StatusCodes.Status502BadGateway) : Ok(data);
    }

    [HttpGet("card")]
    public async Task<IActionResult> CardUsage([FromQuery] string set = "", [FromQuery] string? size = null, [FromQuery] string code = "")
    {
        if (!CardPages.IsCode(code)) return BadRequest(new { detail = "invalid code" });
        var (data, err) = await _top.CardUsageAsync(set, size, code);
        return data == null ? Problem(err, statusCode: StatusCodes.Status502BadGateway) : Ok(data);
    }

    [HttpGet("decks")]
    public async Task<IActionResult> Decks([FromQuery] string set = "", [FromQuery] string? size = null, [FromQuery] string leader = "")
    {
        var (data, err) = await _top.DecksAsync(set, size, leader);
        return data == null ? Problem(err, statusCode: StatusCodes.Status502BadGateway) : Ok(data);
    }
}

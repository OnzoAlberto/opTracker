using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

/// <summary>carica a mano la copia dei tornei di Egman (file egman-tournaments.json) quando il server non riesce a scaricarla: riservato all'amministratore</summary>
[Route("api/admin/top-cache")]
public class AdminTopCacheController : ApiControllerBase
{
    public const int MaxBytes = 25_000_000;
    private readonly TopService _top;

    public AdminTopCacheController(Db db, AuthService auth, TopService top) : base(db, auth) => _top = top;

    [HttpPut]
    [RequestSizeLimit(MaxBytes)]
    public async Task<IActionResult> Put(CancellationToken ct)
    {
        if (!IsOwner) return AdminOnly();
        using var reader = new StreamReader(Request.Body);
        var text = await reader.ReadToEndAsync(ct);
        if (text.Length > MaxBytes) return Bad("File too large.");
        var (ok, err, count) = _top.Import(text);
        return ok ? Ok(new { tournaments = count }) : Bad(err);
    }
}

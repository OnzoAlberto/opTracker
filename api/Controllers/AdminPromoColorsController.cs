using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>colori impostati a mano per i codici (soprattutto promo) che il catalogo non classifica: riservato all'amministratore</summary>
[Route("api/admin/promo-colors")]
public class AdminPromoColorsController : ApiControllerBase
{
    public AdminPromoColorsController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult List() => IsOwner ? Ok(Db.PromoColors()) : AdminOnly();

    [HttpPut("{code}")]
    public IActionResult Set(string code, [FromBody] PromoColorInput body)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.CardCode(code)) return Bad("Invalid card code.");
        var color = Check.PromoColor(body.Color);
        if (color == null) return Bad("Choose one or two colors: " + string.Join(", ", Db.CardColors) + ".");
        return Db.SetPromoColor(code, color) ? NoContent() : Bad($"Too many colors set (max {Db.MaxPromoColors}).");
    }

    [HttpDelete("{code}")]
    public IActionResult Remove(string code)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.CardCode(code)) return Bad("Invalid card code.");
        Db.RemovePromoColor(code);
        return NoContent();
    }
}

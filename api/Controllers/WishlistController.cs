using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

[Route("api/wishlist")]
public class WishlistController : ApiControllerBase
{
    public WishlistController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult Get() => Ok(Me.Wishlist());

    [HttpPut("{imageId}")]
    public IActionResult SetWanted(string imageId, [FromBody] QtyBody body)
    {
        if (!Check.ImageId(imageId) || !Check.Qty(body.Qty)) return Bad("Dati non validi.");
        if (!Me.SetWanted(imageId, body.Qty)) return Bad("Limite di carte raggiunto.");
        return NoContent();
    }
}

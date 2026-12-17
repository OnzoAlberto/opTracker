using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>carte inserite o corrette a mano dall'amministratore e conflitti con i dati delle API</summary>
[Route("api/admin/catalog")]
public class AdminCatalogController : ApiControllerBase
{
    public AdminCatalogController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet("cards")]
    public IActionResult List() => IsOwner ? Ok(Db.Overrides()) : AdminOnly();

    [HttpPost("cards")]
    public IActionResult Create([FromBody] Dictionary<string, string?> body)
    {
        if (!IsOwner) return AdminOnly();
        body.TryGetValue("card_image_id", out var imageId);
        body.TryGetValue("card_set_id", out var setId);
        body.TryGetValue("card_name", out var name);
        imageId = imageId?.Trim();
        setId = setId?.Trim();
        if (!Check.ImageId(imageId) || !Check.ImageId(setId)) return Bad("Card code and image id are required (letters, digits, - _ .).");
        if (CardFields.Norm(name) == null) return Bad("The name is required.");
        var card = new CardRow { CardImageId = imageId, CardSetId = setId };
        foreach (var f in CardFields.Editable)
        {
            body.TryGetValue(f, out var v);
            if (Check.CardField(f, v) is { } err) return Bad(err);
            CardFields.Set(card, f, v);
        }
        return Db.CreateCard(card) ? Ok(new { imageId }) : Problem("A card with this image id already exists.", statusCode: StatusCodes.Status409Conflict);
    }

    [HttpPut("cards/{imageId}")]
    public IActionResult Edit(string imageId, [FromBody] Dictionary<string, string?> body)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.ImageId(imageId)) return Bad("Invalid image id.");
        foreach (var (f, v) in body)
            if (CardFields.Editable.Contains(f) && Check.CardField(f, v) is { } err) return Bad(err);
        return Db.EditCard(imageId, body) ? NoContent() : NotFound();
    }

    [HttpPost("cards/{imageId}/resolve")]
    public IActionResult Resolve(string imageId, [FromBody] ResolveInput input)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.ImageId(imageId)) return Bad("Invalid image id.");
        if (input.Action is not ("api" or "mine")) return Bad("Invalid action.");
        if (!CardFields.Editable.Contains(input.Field)) return Bad("Invalid field.");
        if (Check.CardField(input.Field, input.Value) is { } err) return Bad(err);
        return Db.ResolveCard(imageId, input.Field, input.Action, input.Value) ? NoContent() : NotFound();
    }

    [HttpDelete("cards/{imageId}")]
    public IActionResult Delete(string imageId)
    {
        if (!IsOwner) return AdminOnly();
        if (!Check.ImageId(imageId)) return Bad("Invalid image id.");
        return Db.DeleteCard(imageId) ? NoContent() : Problem("Only cards created by hand can be deleted.", statusCode: StatusCodes.Status409Conflict);
    }
}

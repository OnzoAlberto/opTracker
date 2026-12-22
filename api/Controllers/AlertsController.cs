using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

public class AlertBody
{
    public double Price { get; set; }
}

/// <summary>soglie di prezzo delle carte in wishlist: l'app avvisa quando il prezzo scende sotto la soglia</summary>
[Route("api/alerts")]
public class AlertsController : ApiControllerBase
{
    public AlertsController(Db db, AuthService auth) : base(db, auth) { }

    [HttpGet]
    public IActionResult Get() => Ok(Me.Alerts());

    [HttpPut("{imageId}")]
    public IActionResult Set(string imageId, [FromBody] AlertBody body)
    {
        if (!Check.ImageId(imageId) || !Check.Money(body.Price)) return Bad("Dati non validi.");
        if (!Me.SetAlert(imageId, body.Price)) return Bad("Limite di avvisi raggiunto.");
        return NoContent();
    }
}

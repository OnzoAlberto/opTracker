using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

/// <summary>pagine pubbliche per i motori di ricerca (elenco dei set e una pagina per set) e relativa sitemap</summary>
public class PagesController : ControllerBase
{
    private readonly Db _db;

    public PagesController(Db db) => _db = db;

    private string BaseUrl => $"{Request.Scheme}://{Request.Host}";

    private List<SetPages.SetInfo> Sets() => SetPages.Build(_db.Catalog(), _db.Prices());

    private ContentResult Html(string html, int status = 200)
    {
        Response.Headers.CacheControl = "public, max-age=3600";
        return new ContentResult { Content = html, ContentType = "text/html; charset=utf-8", StatusCode = status };
    }

    [HttpGet("/sets")]
    public IActionResult Index() => Html(SetPages.IndexPage(BaseUrl, Sets()));

    [HttpGet("/sets/{key}")]
    public IActionResult Set(string key)
    {
        var sets = Sets();
        var i = sets.FindIndex(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
        if (i < 0) return Html(SetPages.NotFoundPage(), StatusCodes.Status404NotFound);
        return Html(SetPages.SetPage(BaseUrl, sets[i], i > 0 ? sets[i - 1] : null, i < sets.Count - 1 ? sets[i + 1] : null));
    }

    [HttpGet("/sitemap-sets.xml")]
    public IActionResult Sitemap()
    {
        Response.Headers.CacheControl = "public, max-age=3600";
        return Content(SetPages.Sitemap(BaseUrl, Sets(), _db.Prices().UpdatedAt ?? DateTime.UtcNow), "application/xml; charset=utf-8");
    }
}

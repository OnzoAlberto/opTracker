using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;

namespace OpTracker.Api.Controllers;

/// <summary>pagine pubbliche per i motori di ricerca (elenco dei set e una pagina per set) e relativa sitemap</summary>
public class PagesController : ControllerBase
{
    private readonly Db _db;

    private readonly string? _publicUrl;

    /// <summary>publicUrl (Site:PublicUrl) fissa l'indirizzo nei link delle pagine e nelle sitemap, così un'intestazione Host falsa non può avvelenarli</summary>
    public PagesController(Db db, IConfiguration? cfg = null)
    {
        _db = db;
        var u = cfg?["Site:PublicUrl"]?.Trim().TrimEnd('/');
        _publicUrl = Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? u : null;
    }

    private string BaseUrl => _publicUrl ?? $"{Request.Scheme}://{Request.Host}";

    private List<SetPages.SetInfo> Sets() => SetPages.Build(_db.Catalog());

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

    [HttpGet("/cards/{code}")]
    public IActionResult Card(string code)
    {
        if (!CardPages.IsCode(code)) return Html(CardPages.NotFoundPage(), StatusCodes.Status404NotFound);
        var catalog = _db.Catalog();
        if (!CardPages.Build(catalog).TryGetValue(code, out var card)) return Html(CardPages.NotFoundPage(), StatusCodes.Status404NotFound);
        var cards = SetPages.Build(catalog).FirstOrDefault(s => s.Key == card.SetKey)?.Cards;
        var i = cards?.ToList().FindIndex(c => string.Equals(c.Code, card.Code, StringComparison.OrdinalIgnoreCase)) ?? -1;
        return Html(CardPages.CardPage(BaseUrl, card, i > 0 ? cards![i - 1] : null, i >= 0 && i < cards!.Count - 1 ? cards[i + 1] : null));
    }

    [HttpGet("/leaders")]
    public IActionResult Leaders()
    {
        var leaders = CardPages.Build(_db.Catalog()).Values.Where(c => c.IsLeader).OrderBy(c => c.Code, StringComparer.Ordinal).ToList();
        return Html(CardPages.LeadersPage(BaseUrl, leaders));
    }

    [HttpGet("/sitemap-cards.xml")]
    public IActionResult CardsSitemap()
    {
        Response.Headers.CacheControl = "public, max-age=3600";
        return Content(CardPages.Sitemap(BaseUrl, CardPages.Build(_db.Catalog()).Values, _db.Prices().UpdatedAt ?? DateTime.UtcNow), "application/xml; charset=utf-8");
    }

    [HttpGet("/sitemap-sets.xml")]
    public IActionResult Sitemap()
    {
        Response.Headers.CacheControl = "public, max-age=3600";
        return Content(SetPages.Sitemap(BaseUrl, Sets(), _db.Prices().UpdatedAt ?? DateTime.UtcNow), "application/xml; charset=utf-8");
    }
}

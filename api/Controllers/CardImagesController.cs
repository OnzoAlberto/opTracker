using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Validation;

namespace OpTracker.Api.Controllers;

/// <summary>
/// immagine di una carta servita dal nostro indirizzo, così il browser può disegnarla in un'immagine da condividere
/// (i siti che ospitano le immagini non permettono di leggerle da un'altra pagina). Solo per utenti con account e solo da host noti.
/// </summary>
[Route("api/card-image")]
public class CardImagesController : ApiControllerBase
{
    public const int MaxBytes = 3_000_000;
    public static readonly string[] DefaultHosts = { "optcgapi.com", "mycardbazar.com" };

    private readonly IHttpClientFactory _http;
    private readonly IConfiguration _cfg;

    public CardImagesController(Db db, AuthService auth, IHttpClientFactory http, IConfiguration cfg) : base(db, auth)
    {
        _http = http;
        _cfg = cfg;
    }

    /// <summary>true se l'indirizzo è https e l'host (o un suo sottodominio) è nell'elenco consentito</summary>
    public static bool Allowed(string? url, IEnumerable<string> hosts)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps || !u.IsDefaultPort) return false;
        return hosts.Any(h => u.Host.Equals(h, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
    }

    [HttpGet("{imageId}")]
    public async Task<IActionResult> Get(string imageId, CancellationToken ct)
    {
        if (IsGuest) return Problem("Sign in to use this.", statusCode: StatusCodes.Status401Unauthorized);
        if (!Check.ImageId(imageId)) return Bad("Invalid image id.");
        var url = Db.Catalog().FirstOrDefault(c => c.CardImageId == imageId)?.CardImage;
        if (string.IsNullOrWhiteSpace(url)) return NotFound();
        var hosts = (_cfg["Images:AllowedHosts"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is { Length: > 0 } custom ? custom : DefaultHosts;
        if (!Allowed(url, hosts)) return Problem("Image host not allowed.", statusCode: StatusCodes.Status403Forbidden);

        try
        {
            using var res = await _http.CreateClient("card-images").GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!res.IsSuccessStatusCode) return Problem("Image not available.", statusCode: StatusCodes.Status502BadGateway);
            var type = res.Content.Headers.ContentType?.MediaType ?? "";
            if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return Problem("Not an image.", statusCode: StatusCodes.Status502BadGateway);
            if (res.Content.Headers.ContentLength is > MaxBytes) return Problem("Image too large.", statusCode: StatusCodes.Status502BadGateway);
            var bytes = await res.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > MaxBytes) return Problem("Image too large.", statusCode: StatusCodes.Status502BadGateway);
            Response.Headers.CacheControl = "private, max-age=86400";
            return File(bytes, type);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return Problem("Image not available.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}

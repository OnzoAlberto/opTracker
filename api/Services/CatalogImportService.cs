using System.Text.Json;
using OpTracker.Api.Persistence;
using OpTracker.Api.Models;

namespace OpTracker.Api.Services;

public record CatalogImportResult(int Count, Dictionary<string, int> Counts, List<string> Errors);

/// <summary>scarica il catalogo carte da optcgapi.com</summary>
public class CatalogImportService
{
    private readonly Db _db;
    private readonly IHttpClientFactory _f;

    public CatalogImportService(Db db, IHttpClientFactory f) { _db = db; _f = f; }

    public async Task<CatalogImportResult> ImportAsync()
    {
        var http = _f.CreateClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("OpTracker/1.0");
        var baseUrl = Environment.GetEnvironmentVariable("OPTCG_API_BASE") ?? "https://optcgapi.com/api/";
        var all = new List<CardRow>();
        var errors = new List<string>();
        var counts = new Dictionary<string, int>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ep in new[] { "allSetCards/", "allSTCards/", "allPromoCards/" })
        {
            try
            {
                var epRows = new List<CardRow>();
                using var stream = await http.GetStreamAsync(baseUrl + ep);
                using var doc = await JsonDocument.ParseAsync(stream);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                    root = root.EnumerateObject().FirstOrDefault(p => p.Value.ValueKind == JsonValueKind.Array).Value;
                if (root.ValueKind != JsonValueKind.Array) throw new Exception("risposta non valida");
                foreach (var e in root.EnumerateArray())
                    if (e.ValueKind == JsonValueKind.Object) epRows.Add(CardRow.From(e));
                // le promo possono avere lo stesso image id di una carta base (es. ST13-016): le tengo separate
                var promo = ep.StartsWith("allPromo");
                var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in epRows)
                {
                    var id = c.CardImageId ?? "";
                    if (promo && taken.Contains(id))
                    {
                        seen[id] = seen.GetValueOrDefault(id) + 1;
                        c.CardImageId = $"{id}_pr{seen[id]}";
                    }
                }
                foreach (var c in epRows) if (c.CardImageId != null) taken.Add(c.CardImageId);
                all.AddRange(epRows);
                counts[ep.TrimEnd('/')] = epRows.Count;
            }
            catch (Exception ex)
            {
                errors.Add($"{ep}: {ex.Message}");
            }
        }
        if (all.Count == 0) throw new InvalidOperationException(string.Join(" | ", errors));
        return new CatalogImportResult(_db.Merge(all), counts, errors);
    }
}

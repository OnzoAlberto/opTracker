using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using OpTracker.Api.Models;

namespace OpTracker.Api.Services;

/// <summary>
/// Pagine HTML pubbliche (una per set) generate dal catalogo, pensate per i motori di ricerca:
/// il contenuto è già nel codice della pagina, senza bisogno di eseguire JavaScript.
/// </summary>
public static class SetPages
{
    public record CardInfo(string Code, string Name, string Rarity, string Type, string Color, string Price);

    public record SetInfo(string Key, string Name, IReadOnlyList<CardInfo> Cards)
    {
        /// <summary>parte dell'indirizzo: /sets/op01</summary>
        public string Slug => Key.ToLowerInvariant();
        /// <summary>OP01 → OP-01</summary>
        public string Label => Regex.Replace(Key, @"^([A-Z]+)(\d+)$", "$1-$2");
    }

    private static readonly Regex AltArt = new(@"_[a-z]+\d+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>raggruppa le carte base per prefisso del codice (OP01, ST01, EB01…)</summary>
    public static List<SetInfo> Build(IEnumerable<CardRow> catalog, PricesFile prices)
    {
        var bySet = new Dictionary<string, (Dictionary<string, int> names, Dictionary<string, CardRow> cards)>();
        foreach (var r in catalog)
        {
            if (string.IsNullOrEmpty(r.CardSetId) || string.IsNullOrEmpty(r.CardImageId)) continue;
            if (AltArt.IsMatch(r.CardImageId)) continue; // alt art e ristampe: la pagina elenca le carte, non le versioni
            var key = r.CardSetId.Split('-')[0].ToUpperInvariant();
            if (key.Length == 0) continue;
            if (!bySet.TryGetValue(key, out var s)) bySet[key] = s = (new(), new());
            var n = (r.SetName ?? "").Trim();
            if (n.Length > 0) s.names[n] = s.names.GetValueOrDefault(n) + 1;
            s.cards.TryAdd(r.CardSetId, r);
        }
        return bySet
            .Select(kv => new SetInfo(
                kv.Key,
                kv.Value.names.OrderByDescending(x => x.Value).Select(x => x.Key).FirstOrDefault() ?? kv.Key,
                kv.Value.cards.Values
                    .OrderBy(c => c.CardSetId, NaturalComparer.Instance)
                    .Select(c => new CardInfo(c.CardSetId!, Clean(c.CardName), Clean(c.Rarity), Clean(c.CardType), Clean(c.CardColor), PriceOf(c, prices)))
                    .ToList()))
            .OrderBy(s => Regex.Match(s.Key, @"^[A-Z]+").Value, StringComparer.Ordinal)
            .ThenBy(s => s.Key, NaturalComparer.Instance)
            .ToList();
    }

    private static string Clean(string? s) => (s ?? "").Trim();

    private static string PriceOf(CardRow c, PricesFile prices)
    {
        if (prices.Prices.TryGetValue(c.CardImageId!, out var p) && p > 0)
            return (prices.Currency == "EUR" ? "€" : prices.Currency + " ") + p.ToString("0.00", CultureInfo.InvariantCulture);
        return double.TryParse(c.MarketPrice, NumberStyles.Float, CultureInfo.InvariantCulture, out var m) && m > 0
            ? "$" + m.ToString("0.00", CultureInfo.InvariantCulture)
            : "";
    }

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    private const string Style = "body{margin:0;background:#0f1220;color:#e8eaf6;font:16px/1.55 system-ui,sans-serif}main{max-width:960px;margin:0 auto;padding:24px 16px 48px}" +
        "a{color:#f5b942}h1{color:#f5b942;margin:.2em 0}table{width:100%;border-collapse:collapse;margin:16px 0}th,td{text-align:left;padding:6px 8px;border-bottom:1px solid #2a3050;font-size:.92rem}" +
        "th{color:#8e96b8}.cta{display:inline-block;margin:8px 0;padding:10px 16px;border-radius:8px;background:#f5b942;color:#0f1220;font-weight:700;text-decoration:none}" +
        "nav,footer{color:#8e96b8;font-size:.9rem}.sets{columns:2;list-style:none;padding:0}.sets li{padding:4px 0}@media(max-width:600px){.sets{columns:1}.hide{display:none}}";

    private static string Layout(string title, string description, string canonical, string body) =>
        "<!doctype html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n" +
        $"<title>{E(title)}</title>\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n" +
        $"<meta name=\"description\" content=\"{E(description)}\">\n<link rel=\"canonical\" href=\"{E(canonical)}\">\n" +
        $"<meta property=\"og:type\" content=\"website\">\n<meta property=\"og:title\" content=\"{E(title)}\">\n<meta property=\"og:description\" content=\"{E(description)}\">\n<meta property=\"og:url\" content=\"{E(canonical)}\">\n" +
        $"<link rel=\"icon\" href=\"/favicon.ico\">\n<style>{Style}</style>\n</head>\n<body>\n<main>\n{body}\n<footer><p><a href=\"/\">One Piece Collection</a> · free One Piece Card Game collection tracker · <a href=\"/sets\">All sets</a></p></footer>\n</main>\n</body>\n</html>\n";

    public static string IndexPage(string baseUrl, IReadOnlyList<SetInfo> sets)
    {
        var sb = new StringBuilder();
        sb.Append("<nav><a href=\"/\">One Piece Collection</a></nav>\n<h1>One Piece Card Game sets</h1>\n");
        sb.Append($"<p>Card lists, rarities and market prices for every One Piece TCG set: {sets.Count} sets in total. Track the cards you own and build decks for free in the app.</p>\n");
        sb.Append("<a class=\"cta\" href=\"/\">Open the app</a>\n<ul class=\"sets\">\n");
        foreach (var s in sets)
            sb.Append($"<li><a href=\"/sets/{E(s.Slug)}\">{E(s.Label)}</a> · {E(s.Name)} ({s.Cards.Count} cards)</li>\n");
        sb.Append("</ul>");
        return Layout("One Piece Card Game sets: card lists and prices | One Piece Collection",
            $"Card lists and market prices for all {sets.Count} One Piece Card Game sets. Track your collection and build decks for free.",
            baseUrl + "/sets", sb.ToString());
    }

    public static string SetPage(string baseUrl, SetInfo set, SetInfo? prev, SetInfo? next)
    {
        var sb = new StringBuilder();
        sb.Append($"<nav><a href=\"/\">One Piece Collection</a> › <a href=\"/sets\">Sets</a> › {E(set.Label)}</nav>\n");
        sb.Append($"<h1>{E(set.Name)} ({E(set.Label)})</h1>\n");
        sb.Append($"<p>Complete card list of {E(set.Name)}: {set.Cards.Count} cards with rarity, type, colour and market price. Mark the cards you own and see what you still need to complete the set, for free.</p>\n");
        sb.Append($"<a class=\"cta\" href=\"/?set={E(set.Key)}\">Track this set in the app</a>\n");
        sb.Append("<table>\n<thead><tr><th>Code</th><th>Name</th><th>Rarity</th><th class=\"hide\">Type</th><th class=\"hide\">Colour</th><th>Price</th></tr></thead>\n<tbody>\n");
        foreach (var c in set.Cards)
            sb.Append($"<tr><td>{E(c.Code)}</td><td>{E(c.Name)}</td><td>{E(c.Rarity)}</td><td class=\"hide\">{E(c.Type)}</td><td class=\"hide\">{E(c.Color)}</td><td>{E(c.Price)}</td></tr>\n");
        sb.Append("</tbody>\n</table>\n<p>");
        if (prev != null) sb.Append($"← <a href=\"/sets/{E(prev.Slug)}\">{E(prev.Label)}</a> ");
        if (next != null) sb.Append($"<a href=\"/sets/{E(next.Slug)}\">{E(next.Label)}</a> →");
        sb.Append("</p>");
        return Layout($"{set.Name} ({set.Label}) card list and prices | One Piece Collection",
            $"All {set.Cards.Count} cards of {set.Name} ({set.Label}) for the One Piece Card Game: rarity, type, colour and market price. Track your collection for free.",
            $"{baseUrl}/sets/{set.Slug}", sb.ToString());
    }

    public static string NotFoundPage() =>
        Layout("Set not found | One Piece Collection", "This set does not exist.", "", "<h1>Set not found</h1>\n<p><a href=\"/sets\">See all sets</a></p>");

    public static string Sitemap(string baseUrl, IReadOnlyList<SetInfo> sets, DateTime lastMod)
    {
        var d = lastMod.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        void Url(string path, string prio) => sb.Append($"  <url><loc>{E(baseUrl + path)}</loc><lastmod>{d}</lastmod><priority>{prio}</priority></url>\n");
        Url("/sets", "0.8");
        foreach (var s in sets) Url("/sets/" + s.Slug, "0.6");
        sb.Append("</urlset>\n");
        return sb.ToString();
    }

    /// <summary>ordine "naturale": OP2 prima di OP10, ST09 prima di ST10</summary>
    private sealed class NaturalComparer : IComparer<string>
    {
        public static readonly NaturalComparer Instance = new();

        public int Compare(string? a, string? b)
        {
            var pa = Regex.Split(a ?? "", @"(\d+)");
            var pb = Regex.Split(b ?? "", @"(\d+)");
            for (var i = 0; i < Math.Min(pa.Length, pb.Length); i++)
            {
                int c = long.TryParse(pa[i], out var x) && long.TryParse(pb[i], out var y)
                    ? x.CompareTo(y)
                    : string.CompareOrdinal(pa[i], pb[i]);
                if (c != 0) return c;
            }
            return pa.Length.CompareTo(pb.Length);
        }
    }
}

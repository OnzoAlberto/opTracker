using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OpTracker.Api.Models;

namespace OpTracker.Api.Services;

/// <summary>
/// Pagine HTML pubbliche per ogni carta (/cards/OP01-001) e l'elenco dei leader (/leaders):
/// testo già nel codice della pagina per i motori di ricerca. Mai prezzi.
/// </summary>
public static class CardPages
{
    public record VersionInfo(string Label, string Rarity);

    public record CardEntry(string Code, string Name, string SetKey, string SetName, string Type, string Color,
        string Cost, string Power, string Counter, string Attribute, string SubTypes, IReadOnlyList<VersionInfo> Versions)
    {
        public bool IsLeader => Type.Equals("Leader", StringComparison.OrdinalIgnoreCase);
        public string Slug => Code.ToLowerInvariant();
    }

    private static readonly Regex AltArt = new(@"_([a-z]+\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Code = new(@"^[A-Za-z0-9]{2,6}-\d{2,4}$", RegexOptions.Compiled);

    /// <summary>un codice è valido per l'indirizzo solo se ha la forma OP01-001 (evita percorsi strani)</summary>
    public static bool IsCode(string? s) => s != null && Code.IsMatch(s);

    /// <summary>una voce per codice carta, con tutte le sue versioni (base, alternative, ristampe)</summary>
    public static Dictionary<string, CardEntry> Build(IEnumerable<CardRow> catalog)
    {
        var groups = new Dictionary<string, List<CardRow>>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in catalog)
        {
            if (string.IsNullOrEmpty(r.CardSetId) || string.IsNullOrEmpty(r.CardImageId) || !IsCode(r.CardSetId)) continue;
            if (!groups.TryGetValue(r.CardSetId, out var l)) groups[r.CardSetId] = l = new();
            l.Add(r);
        }
        var res = new Dictionary<string, CardEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, rows) in groups)
        {
            var main = rows.FirstOrDefault(r => !AltArt.IsMatch(r.CardImageId!)) ?? rows[0];
            var versions = rows
                .OrderBy(r => AltArt.IsMatch(r.CardImageId!) ? 1 : 0).ThenBy(r => r.CardImageId, StringComparer.Ordinal)
                .Select(r => new VersionInfo(VersionLabel(r.CardImageId!), Clean(r.Rarity)))
                .ToList();
            res[code] = new CardEntry(code.ToUpperInvariant(), Clean(main.CardName), code.Split('-')[0].ToUpperInvariant(), Clean(main.SetName),
                Clean(main.CardType), Clean(main.CardColor), Clean(main.CardCost), Clean(main.CardPower), Clean(main.CounterAmount),
                Clean(main.Attribute), Clean(main.SubTypes), versions);
        }
        return res;
    }

    private static string Clean(string? s) => (s ?? "").Trim();

    private static string VersionLabel(string imageId)
    {
        var m = AltArt.Match(imageId);
        return m.Success ? "Alternative art " + m.Groups[1].Value.ToUpperInvariant() : "Base";
    }

    private static string E(string? s) => SetPages.E(s);

    private static string Label(string setKey) => Regex.Replace(setKey, @"^([A-Z]+)(\d+)$", "$1-$2");


    private static void Row(StringBuilder sb, string label, string value)
    {
        if (value == "" || value == "-") return;
        sb.Append($"<tr><th>{E(label)}</th><td>{E(value)}</td></tr>\n");
    }

    public static string CardPage(string baseUrl, CardEntry c, SetPages.CardInfo? prev, SetPages.CardInfo? next)
    {
        var setLabel = Label(c.SetKey);
        var sb = new StringBuilder();
        sb.Append($"<nav><a href=\"/\">One Piece Collection</a> › <a href=\"/sets\">Sets</a> › <a href=\"/sets/{E(c.SetKey.ToLowerInvariant())}\">{E(setLabel)}</a> › {E(c.Code)}</nav>\n");
        sb.Append($"<h1>{E(c.Name)} ({E(c.Code)})</h1>\n");
        var kind = c.Type != "" ? c.Type + " card" : "card";
        var colour = c.Color != "" ? c.Color + " " : "";
        sb.Append($"<p>{E(c.Name)} is a {E(colour)}{E(kind)} of the One Piece Card Game, from {E(c.SetName != "" ? c.SetName : setLabel)} ({E(setLabel)}). ");
        sb.Append($"It has {c.Versions.Count} version{(c.Versions.Count == 1 ? "" : "s")}. Mark the copies you own and see where the card is played, for free.</p>\n");
        sb.Append($"<a class=\"cta\" href=\"/?card={E(c.Code)}\">Open this card in the app</a>\n");
        sb.Append("<table>\n<tbody>\n");
        Row(sb, "Code", c.Code);
        Row(sb, "Set", (c.SetName != "" ? c.SetName + " " : "") + "(" + setLabel + ")");
        Row(sb, "Type", c.Type);
        Row(sb, "Colour", c.Color);
        Row(sb, "Cost", c.Cost);
        Row(sb, "Power", c.Power);
        Row(sb, "Counter", c.Counter);
        Row(sb, "Attribute", c.Attribute);
        Row(sb, "Types", c.SubTypes);
        sb.Append("</tbody>\n</table>\n<h2>Versions</h2>\n<ul>\n");
        foreach (var v in c.Versions) sb.Append($"<li>{E(v.Label)}{(v.Rarity != "" ? " · " + E(v.Rarity) : "")}</li>\n");
        sb.Append("</ul>\n<p>");
        if (prev != null) sb.Append($"← <a href=\"/cards/{E(prev.Code.ToLowerInvariant())}\">{E(prev.Code)}</a> ");
        if (next != null) sb.Append($"<a href=\"/cards/{E(next.Code.ToLowerInvariant())}\">{E(next.Code)}</a> →");
        sb.Append("</p>");
        var title = $"{c.Name} ({c.Code}) | One Piece Card Game card | One Piece Collection";
        var desc = $"{c.Name} ({c.Code}): {(c.Type != "" ? c.Type + ", " : "")}{(c.Color != "" ? c.Color + ", " : "")}{setLabel}. Versions, rarity and stats of this One Piece Card Game card.";
        return SetPages.Layout(title, desc, $"{baseUrl}/cards/{c.Slug}", sb.ToString());
    }

    public static string LeadersPage(string baseUrl, IReadOnlyList<CardEntry> leaders)
    {
        var sb = new StringBuilder();
        sb.Append("<nav><a href=\"/\">One Piece Collection</a> › Leaders</nav>\n<h1>One Piece Card Game leaders</h1>\n");
        sb.Append($"<p>All {leaders.Count} Leader cards of the One Piece Card Game, with colour and set. Open a Leader to see its versions and track it in your collection.</p>\n");
        sb.Append("<ul class=\"sets\">\n");
        foreach (var l in leaders)
            sb.Append($"<li><a href=\"/cards/{E(l.Slug)}\">{E(l.Code)}</a> · {E(l.Name)}{(l.Color != "" ? " (" + E(l.Color) + ")" : "")}</li>\n");
        sb.Append("</ul>");
        return SetPages.Layout("One Piece Card Game leaders | One Piece Collection",
            $"The {leaders.Count} Leader cards of the One Piece Card Game with colour, set and versions. Track your collection for free.",
            baseUrl + "/leaders", sb.ToString());
    }

    public static string NotFoundPage() =>
        SetPages.Layout("Card not found | One Piece Collection", "This card does not exist.", "", "<h1>Card not found</h1>\n<p><a href=\"/sets\">See all sets</a></p>");

    public static string Sitemap(string baseUrl, IEnumerable<CardEntry> cards, DateTime lastMod)
    {
        var d = lastMod.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        void Url(string path, string prio) => sb.Append($"  <url><loc>{E(baseUrl + path)}</loc><lastmod>{d}</lastmod><priority>{prio}</priority></url>\n");
        Url("/leaders", "0.7");
        foreach (var c in cards.OrderBy(c => c.Code, StringComparer.Ordinal)) Url("/cards/" + c.Slug, c.IsLeader ? "0.6" : "0.5");
        sb.Append("</urlset>\n");
        return sb.ToString();
    }
}

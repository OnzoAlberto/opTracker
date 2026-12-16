using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpTracker.Api.Services;

/// <summary>Una lista presa da onepiecetopdecks.com (formato inglese).</summary>
public record ExternalDeck(string Leader, Dictionary<string, int> Cards, string Tournament, string Date, int Place, string Player);

/// <summary>
/// Liste dei mazzi dal sito onepiecetopdecks.com, solo formato inglese, solo tornei grandi e solo liste con autore e piazzamento.
/// Le pagine sono lette in HTML e tenute in cache su disco; se il sito cambia o non risponde si torna a una lista vuota.
/// </summary>
public class TopDecksSource
{
    const string Index = "https://onepiecetopdecks.com/deck-list/";
    static readonly TimeSpan Ttl = TimeSpan.FromHours(12);

    private readonly IWebHostEnvironment _env;
    private readonly IHttpClientFactory _f;
    readonly SemaphoreSlim _gate = new(1, 1);
    /// <summary>quando è fallito l'ultimo tentativo di ogni set: per 10 minuti non si riprova (un sito giù non deve bloccare ogni richiesta)</summary>
    readonly Dictionary<string, DateTime> _failedAt = new();

    public TopDecksSource(IWebHostEnvironment env, IHttpClientFactory f) { _env = env; _f = f; }

    /// <summary>liste per un set (es. "OP18"); vuota se il sito non è raggiungibile o non ha pagine per quel set</summary>
    public async Task<List<ExternalDeck>> GetAsync(string set)
    {
        if (!Regex.IsMatch(set, "^[A-Za-z]{1,4}[0-9]{1,3}$")) return new();
        await _gate.WaitAsync();
        try
        {
            var dir = Path.Combine(_env.ContentRootPath, "data", "stats");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"topdecks-{set.ToLowerInvariant()}.json");
            var cached = ReadCache(file);
            if (cached != null && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < Ttl) return cached;
            if (_failedAt.TryGetValue(set, out var failed) && DateTime.UtcNow - failed < TimeSpan.FromMinutes(10)) return cached ?? new();
            try
            {
                var http = _f.CreateClient();
                http.Timeout = TimeSpan.FromSeconds(20);
                http.DefaultRequestHeaders.UserAgent.ParseAdd("OpTracker/1.0 (uso personale; cache locale)");
                var links = FindLinks(await http.GetStringAsync(Index), set);
                var decks = new List<ExternalDeck>();
                foreach (var url in links.Take(2)) decks.AddRange(ParsePage(await http.GetStringAsync(url)));
                File.WriteAllText(file, JsonSerializer.Serialize(decks));
                return decks;
            }
            catch
            {
                _failedAt[set] = DateTime.UtcNow;
                return cached ?? new();
            }
        }
        finally { _gate.Release(); }
    }

    static List<ExternalDeck>? ReadCache(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<List<ExternalDeck>>(File.ReadAllText(file)) : null; }
        catch { return null; }
    }

    /// <summary>pagine in formato inglese dell'indice che parlano del set (es. "english-eb05op18-deck-list-...")</summary>
    public static List<string> FindLinks(string indexHtml, string set)
    {
        var token = new Regex($"(?<![a-z]){Regex.Escape(set.ToLowerInvariant())}(?![0-9])");
        return Regex.Matches(indexHtml, "href=[\"'](https://onepiecetopdecks\\.com/deck-list/english-[^\"'#?\\s]+)[\"']", RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value)
            .Where(u => token.IsMatch(u.ToLowerInvariant()))
            .Distinct()
            .ToList();
    }

    static readonly Regex BigEvent = new(@"\b(fs|tc|flagship|treasure|regionals?|championships?|nationals?|worlds?|premier)\b", RegexOptions.IgnoreCase);
    static readonly Regex Entry = new(@"(\d+)n([A-Za-z0-9]+-\d{3})(?:_[A-Za-z0-9]+)?a", RegexOptions.IgnoreCase);

    /// <summary>
    /// Legge la tabella della pagina: una riga per lista, colonne trovate dall'intestazione (con l'ordine noto del sito come riserva).
    /// Tiene solo righe con lista di 51 carte (leader + 50), autore, piazzamento e torneo grande.
    /// </summary>
    public static List<ExternalDeck> ParsePage(string html)
    {
        var rows = Regex.Matches(html, "<tr[^>]*>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase)
            .Select(m => (Raw: m.Groups[1].Value, Cells: Regex.Matches(m.Groups[1].Value, "<t[dh][^>]*>(.*?)</t[dh]>", RegexOptions.Singleline | RegexOptions.IgnoreCase)
                .Select(c => Clean(c.Groups[1].Value)).ToList()))
            .Where(r => r.Cells.Count > 0).ToList();
        var head = rows.FirstOrDefault(r => r.Cells.Any(c => c.Equals("Placement", StringComparison.OrdinalIgnoreCase))).Cells;
        int Col(string name, int fallback)
        {
            var i = head?.FindIndex(c => c.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? -1;
            return i >= 0 ? i : fallback;
        }
        int cDate = Col("Date", 5), cAuthor = Col("Author", 7), cPlace = Col("Placement", 8), cTour = Col("Tournament", 9);
        var need = new[] { cDate, cAuthor, cPlace, cTour }.Max() + 1;

        var res = new List<ExternalDeck>();
        foreach (var (raw, r) in rows)
        {
            if (r.Count < need || ReferenceEquals(r, head)) continue;
            var author = r[cAuthor];
            var tour = r[cTour];
            var pm = Regex.Match(r[cPlace], @"^\s*(?:T|Top\s*)?(\d+)", RegexOptions.IgnoreCase);
            if (author == "" || !pm.Success || !BigEvent.IsMatch(tour)) continue;

            var entries = Entry.Matches(string.Join(" ", r.Take(2))).ToList();
            if (entries.Count == 0) entries = Entry.Matches(WebUtility.HtmlDecode(raw)).ToList();
            if (entries.Count == 0 || entries[0].Groups[1].Value != "1") continue;
            var cards = new Dictionary<string, int>();
            foreach (var e in entries)
            {
                var code = e.Groups[2].Value.ToUpperInvariant();
                cards[code] = cards.GetValueOrDefault(code) + int.Parse(e.Groups[1].Value);
            }
            if (cards.Values.Sum() != 51) continue;

            var dm = Regex.Match(r[cDate], @"(\d{1,2})/(\d{1,2})/(\d{4})");
            var date = dm.Success ? $"{dm.Groups[3].Value}-{int.Parse(dm.Groups[1].Value):00}-{int.Parse(dm.Groups[2].Value):00}" : "";
            res.Add(new ExternalDeck(entries[0].Groups[2].Value.ToUpperInvariant(), cards, tour, date, int.Parse(pm.Groups[1].Value), author));
        }
        return res;
    }

    static string Clean(string cell) =>
        Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(cell, "<[^>]+>", " ")), @"\s+", " ").Trim();
}

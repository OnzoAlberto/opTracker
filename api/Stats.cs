using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Statistiche dei tornei, lette dalle pagine pubbliche di Limitless (onepiece.limitlesstcg.com) e messe in cache su disco.</summary>
static class Stats
{
    static readonly SemaphoreSlim Gate = new(1, 1);
    static DateTime _last = DateTime.MinValue;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    static string Base => (Environment.GetEnvironmentVariable("LIMITLESS_BASE") ?? "https://onepiece.limitlesstcg.com").TrimEnd('/');

    public static void MapStats(this RouteGroupBuilder api)
    {
        api.MapGet("/stats/meta", (HttpContext c, IWebHostEnvironment env, IHttpClientFactory f) =>
        {
            var q = c.Request.Query;
            var rank = Pick(q["rank"], "points", "count", "wins");
            var time = Pick(q["time"], "", "1months", "3months", "6months", "12months");
            var type = Pick(q["type"], "", "regional", "treasure", "championship", "unofficial", "offline", "online");
            var region = Pick(q["region"], "", "eu", "na", "la", "oc", "asia");
            // senza filtri: formato attuale (come /decks). Con filtri il sito vuole tutti i parametri, "all" = nessun filtro
            var played = type is "offline" or "online" ? type : "";
            var kind = type is "offline" or "online" ? "" : type;
            var url = $"/decks?rank={rank}";
            if (time != "" || type != "" || region != "")
                url += $"&time={(time == "" ? "all" : time)}&type={(kind == "" ? "all" : kind)}&format=all&region={(region == "" ? "all" : region)}&played={(played == "" ? "all" : played)}";
            return Cached(env, f, url, TimeSpan.FromHours(6), q["refresh"] == "1", ParseMeta);
        });

        api.MapGet("/stats/deck/{id:int}", (int id, HttpContext c, IWebHostEnvironment env, IHttpClientFactory f) =>
            Cached(env, f, $"/decks/{id}", TimeSpan.FromHours(12), c.Request.Query["refresh"] == "1", h => ParseDeck(h, id)));

        api.MapGet("/stats/list/{id:int}", (int id, IWebHostEnvironment env, IHttpClientFactory f) =>
            Cached(env, f, $"/decks/list/{id}", TimeSpan.FromDays(30), false, h => ParseList(h, id)));
    }

    static string Pick(string? v, string def, params string[] others) =>
        v != null && (v == def || others.Contains(v)) ? v : def;

    static async Task<IResult> Cached(IWebHostEnvironment env, IHttpClientFactory f, string path, TimeSpan ttl, bool refresh, Func<string, object> parse)
    {
        var dir = Path.Combine(env.ContentRootPath, "data", "stats");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(path)))[..16] + ".json");
        var cached = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : (DateTime?)null;
        if (!refresh && cached != null && DateTime.UtcNow - cached < ttl)
            return Results.Text(File.ReadAllText(file), "application/json");
        try
        {
            var html = await Fetch(f, Base + path);
            var obj = parse(html);
            var text = JsonSerializer.Serialize(new { fetchedAt = DateTime.UtcNow, data = obj }, Json);
            File.WriteAllText(file, text);
            return Results.Text(text, "application/json");
        }
        catch (Exception ex)
        {
            // se Limitless non risponde, meglio i dati vecchi che niente
            if (cached != null) return Results.Text(File.ReadAllText(file), "application/json");
            return Results.Problem($"Limitless non raggiungibile: {ex.Message}", statusCode: 502);
        }
    }

    static async Task<string> Fetch(IHttpClientFactory f, string url)
    {
        await Gate.WaitAsync();
        try
        {
            var wait = TimeSpan.FromMilliseconds(500) - (DateTime.UtcNow - _last);
            if (wait > TimeSpan.Zero) await Task.Delay(wait);
            var http = f.CreateClient();
            http.Timeout = TimeSpan.FromSeconds(30);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd("OpTracker/1.0 (uso personale; cache locale)");
            using var res = await http.SendAsync(req);
            _last = DateTime.UtcNow;
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadAsStringAsync();
        }
        finally { Gate.Release(); }
    }

    static string Clean(string s) => WebUtility.HtmlDecode(Regex.Replace(s, "<.*?>", "", RegexOptions.Singleline)).Trim();

    static readonly Regex MetaRow = new(
        @"<td>\s*(\d+)\s*</td>\s*<td>(.*?)</td>\s*<td>\s*<a class=""deck-link"" href=""/decks/(\d+)"">\s*(?:<span class=""sm-only"">(.*?)</span>\s*)?<span>(.*?)</span>\s*</a>\s*</td>\s*<td>\s*([\d.,]+)\s*</td>\s*<td>\s*([\d.,]+)%\s*</td>",
        RegexOptions.Singleline);
    static readonly Regex LeaderImg = new(@"data-src=""([^""]+/([A-Z0-9]+-\d+)_[A-Z]+\.\w+)""");

    public static object ParseMeta(string html)
    {
        var rows = new List<object>();
        foreach (Match m in MetaRow.Matches(html))
        {
            var img = LeaderImg.Match(m.Groups[2].Value);
            var colors = Clean(m.Groups[4].Value);
            var leader = Clean(m.Groups[5].Value);
            rows.Add(new
            {
                rank = int.Parse(m.Groups[1].Value),
                id = int.Parse(m.Groups[3].Value),
                name = (colors == "" ? leader : colors + " " + leader),
                colors,
                leader,
                leaderCode = img.Success ? img.Groups[2].Value : "",
                image = img.Success ? img.Groups[1].Value : "",
                points = double.Parse(m.Groups[6].Value.Replace(",", ""), System.Globalization.CultureInfo.InvariantCulture),
                share = double.Parse(m.Groups[7].Value, System.Globalization.CultureInfo.InvariantCulture),
            });
        }
        // tabella presente ma vuota = nessun torneo nel periodo scelto; senza tabella il sito è cambiato
        if (rows.Count == 0 && !Regex.IsMatch(html, @"<th>\s*Deck\s*</th>"))
            throw new Exception("tabella dei mazzi non riconosciuta (il sito potrebbe essere cambiato)");
        return rows;
    }

    static readonly Regex CoreCard = new(
        @"class=""core-card"">.*?data-card=""([A-Z0-9]+-\d+)"".*?<span class=""share""[^>]*>\s*(\d+)\s+in\s+([\d.]+)%",
        RegexOptions.Singleline);
    static readonly Regex Tourn = new(@"<th class=""sub-heading""[^>]*>\s*<a href=""/tournaments/(\d+)"">(.*?)</a>", RegexOptions.Singleline);
    static readonly Regex ResRow = new(
        @"<tr>\s*<td>(.*?)</td>\s*<td>(.*?)</td>\s*<td>\s*<a href=""/players/\d+"">(.*?)</a>\s*</td>\s*<td>\s*<a href=""/decks/list/(\d+)""",
        RegexOptions.Singleline);

    public static object ParseDeck(string html, int id)
    {
        var h1 = Regex.Match(html, @"<h1[^>]*>(.*?)</h1>", RegexOptions.Singleline);
        var title = Regex.Match(html, @"<title>(.*?) - Deck Overview", RegexOptions.Singleline);
        var name = h1.Success ? Clean(h1.Groups[1].Value) : title.Success ? Clean(title.Groups[1].Value) : $"Mazzo {id}";
        var core = CoreCard.Matches(html).Select(m => new
        {
            code = m.Groups[1].Value,
            qty = int.Parse(m.Groups[2].Value),
            pct = double.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture),
        }).ToList();

        // risultati: righe di intestazione torneo alternate a righe di piazzamenti
        var events = new List<(int pos, int id, string name)>();
        foreach (Match m in Tourn.Matches(html)) events.Add((m.Index, int.Parse(m.Groups[1].Value), Clean(m.Groups[2].Value)));
        var results = new List<object>();
        foreach (Match m in ResRow.Matches(html))
        {
            var ev = events.LastOrDefault(e => e.pos < m.Index);
            results.Add(new
            {
                tournament = ev.name ?? "",
                tournamentId = ev.id,
                format = Clean(m.Groups[1].Value),
                place = Clean(m.Groups[2].Value),
                player = Clean(m.Groups[3].Value),
                listId = int.Parse(m.Groups[4].Value),
            });
        }
        return new { id, name, core, results };
    }

    static readonly Regex DeckCard = new(@"class=""decklist-card""\s+data-count=""(\d+)""\s+data-id=""([A-Z0-9]+-\d+)""");

    public static object ParseList(string html, int id)
    {
        var t = Regex.Match(html, @"<title>(.*?)\s+[–-]\s+Limitless", RegexOptions.Singleline);
        var name = t.Success ? Clean(t.Groups[1].Value) : $"Lista {id}";
        var cards = new List<(string code, int qty)>();
        foreach (Match m in DeckCard.Matches(html))
        {
            var code = m.Groups[2].Value;
            var qty = int.Parse(m.Groups[1].Value);
            var i = cards.FindIndex(c => c.code == code);
            if (i >= 0) cards[i] = (code, cards[i].qty + qty); else cards.Add((code, qty));
        }
        if (cards.Count == 0) throw new Exception("lista non riconosciuta (il sito potrebbe essere cambiato)");
        return new
        {
            id,
            name,
            cards = cards.Select(c => new { c.code, c.qty }),
            text = string.Join("\n", cards.Select(c => $"{c.qty}x{c.code}")),
        };
    }
}

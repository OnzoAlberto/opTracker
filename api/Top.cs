using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>Top decks: meta dei tornei da Egman Deck Builder (JSON pubblico usato dalla loro pagina), in cache su disco.</summary>
static class Top
{
    const string Url = "https://deckbuilder.egmanevents.com/api/tournaments/optcg";
    static readonly SemaphoreSlim Gate = new(1, 1);
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    static JsonArray? _mem;
    static DateTime _memAt;

    public static void MapTop(this RouteGroupBuilder api)
    {
        api.MapGet("/top/meta", async (HttpContext c, IWebHostEnvironment env, IHttpClientFactory f) =>
        {
            var (all, at, err) = await Load(env, f, c.Request.Query["refresh"] == "1");
            if (all == null) return Results.Problem(err, statusCode: 502);
            var sets = all.Select(t => Str(t, "set_group")).Where(s => s != "").Distinct()
                .OrderByDescending(s => s, StringComparer.Ordinal).ToList();
            var set = c.Request.Query["set"].ToString();
            if (!sets.Contains(set)) set = sets.FirstOrDefault() ?? "";
            var size = Size(c.Request.Query["size"]);
            var ev = Filter(all, set, size).ToList();

            var rows = new Dictionary<string, Row>();
            foreach (var t in ev)
            {
                var date = Str(t, "start_date");
                foreach (var b in Arr(t, "leader_breakdown"))
                {
                    var code = Str(b, "deck_type"); if (code == "") continue;
                    var r = rows.TryGetValue(code, out var x) ? x : rows[code] = new Row { Code = code };
                    r.Players += Int(b, "count");
                    r.Events++;
                    if (string.CompareOrdinal(date, r.Last) > 0) r.Last = date;
                }
                foreach (var b in Arr(t, "top_cut_breakdown"))
                {
                    var code = Str(b, "deck_type"); if (code == "") continue;
                    var r = rows.TryGetValue(code, out var x) ? x : rows[code] = new Row { Code = code };
                    r.TopCut += Int(b, "count");
                }
                foreach (var p in Arr(t, "tournament_results"))
                {
                    var code = Str(p, "deck_type"); if (code == "") continue;
                    var r = rows.TryGetValue(code, out var x) ? x : rows[code] = new Row { Code = code };
                    if (Int(p, "placement") == 1) r.Wins++;
                    if (r.Colors.Count == 0 && p["deck_colors"] is JsonArray cs) r.Colors = cs.Select(v => v?.ToString() ?? "").ToList();
                }
            }
            var players = rows.Values.Sum(r => r.Players);
            var cut = rows.Values.Sum(r => r.TopCut);
            var list = rows.Values.Where(r => r.Players > 0 || r.TopCut > 0).OrderByDescending(r => r.Players).ThenByDescending(r => r.TopCut)
                .Select(r => new
                {
                    code = r.Code, colors = r.Colors, players = r.Players, events = r.Events, wins = r.Wins, topCut = r.TopCut, last = r.Last,
                    share = players == 0 ? 0 : 100.0 * r.Players / players,
                    topCutShare = cut == 0 ? 0 : 100.0 * r.TopCut / cut,
                    conversion = r.Players == 0 || cut == 0 ? 0 : (100.0 * r.TopCut / cut) / (100.0 * r.Players / players),
                }).ToList();
            return Results.Json(new { fetchedAt = at, sets, set, size, events = ev.Count, players, rows = list }, Json);
        });

        api.MapGet("/top/decks", async (HttpContext c, IWebHostEnvironment env, IHttpClientFactory f) =>
        {
            var (all, at, err) = await Load(env, f, false);
            if (all == null) return Results.Problem(err, statusCode: 502);
            var leader = c.Request.Query["leader"].ToString();
            var ev = Filter(all, c.Request.Query["set"].ToString(), Size(c.Request.Query["size"]));
            var res = new List<(string date, int place, object item, Dictionary<string, int> cards)>();
            foreach (var t in ev)
                foreach (var p in Arr(t, "tournament_results"))
                {
                    if (Str(p, "deck_type") != leader) continue;
                    var cards = Cards(p);
                    if (cards.Count == 0) continue;
                    var place = Int(p, "placement");
                    var text = string.Join("\n", cards.Select(k => $"{k.Value}x{k.Key}"));
                    res.Add((Str(t, "start_date"), place == 0 ? 999 : place, new
                    {
                        tournament = Str(t, "tournament_name"), date = Str(t, "start_date"), players = Int(t, "player_count"),
                        place, player = Str(p, "player_name"), text,
                    }, cards));
                }
            var n = res.Count;
            var core = res.SelectMany(r => r.cards).GroupBy(k => k.Key)
                .Select(g => new { code = g.Key, pct = 100.0 * g.Count() / Math.Max(1, n), qty = (int)Math.Round(g.Average(k => (double)k.Value)) })
                .Where(x => x.code != leader).OrderByDescending(x => x.pct).ThenBy(x => x.code).Take(24).ToList();
            var results = res.OrderBy(r => r.place).ThenByDescending(r => r.date).Take(40).Select(r => r.item).ToList();
            return Results.Json(new { fetchedAt = at, decks = n, core, results }, Json);
        });
    }

    class Row { public string Code = ""; public List<string> Colors = new(); public int Players, Events, Wins, TopCut; public string Last = ""; }

    static string Size(string? s) => s is "large" or "small" ? s : "all";

    static IEnumerable<JsonObject> Filter(JsonArray all, string set, string size) =>
        all.OfType<JsonObject>().Where(t =>
        {
            var type = Str(t, "event_type");
            if (type == "Total Leader Data") return false;
            if (set != "" && Str(t, "set_group") != set) return false;
            return size == "all" || (size == "large") == (type == "Large Official Event");
        });

    static Dictionary<string, int> Cards(JsonNode p)
    {
        var d = new Dictionary<string, int>();
        var url = p["deck_list_url"] is JsonArray a ? a.FirstOrDefault()?.ToString() : p["deck_list_url"]?.ToString();
        var q = url == null ? "" : url[(url.IndexOf("deck=", StringComparison.Ordinal) + 5)..];
        if (url == null || !url.Contains("deck=")) return d;
        q = q.Split('&')[0];
        foreach (var part in q.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split(':');
            if (kv.Length == 2 && int.TryParse(kv[1], out var n) && n > 0) d[kv[0]] = d.GetValueOrDefault(kv[0]) + n;
        }
        return d;
    }

    static string Str(JsonNode? n, string k) => n?[k]?.ToString() ?? "";
    static int Int(JsonNode? n, string k) => int.TryParse(n?[k]?.ToString(), out var v) ? v : 0;
    static IEnumerable<JsonNode> Arr(JsonNode n, string k) => n[k] is JsonArray a ? a.OfType<JsonNode>() : Enumerable.Empty<JsonNode>();

    static async Task<(JsonArray? data, DateTime at, string err)> Load(IWebHostEnvironment env, IHttpClientFactory f, bool refresh)
    {
        await Gate.WaitAsync();
        try
        {
            var dir = Path.Combine(env.ContentRootPath, "data", "stats");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "egman-tournaments.json");
            var fresh = _mem != null && DateTime.UtcNow - _memAt < TimeSpan.FromHours(6);
            if (fresh && !refresh) return (_mem, _memAt, "");
            var cached = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : (DateTime?)null;
            if (!refresh && cached != null && DateTime.UtcNow - cached < TimeSpan.FromHours(6))
            {
                _mem = JsonNode.Parse(File.ReadAllText(file)) as JsonArray; _memAt = cached.Value;
                if (_mem != null) return (_mem, _memAt, "");
            }
            try
            {
                var http = f.CreateClient();
                http.Timeout = TimeSpan.FromSeconds(60);
                using var req = new HttpRequestMessage(HttpMethod.Get, Url);
                req.Headers.UserAgent.ParseAdd("OpTracker/1.0 (uso personale; cache locale)");
                using var r = await http.SendAsync(req);
                r.EnsureSuccessStatusCode();
                var text = await r.Content.ReadAsStringAsync();
                var arr = JsonNode.Parse(text) as JsonArray ?? throw new Exception("risposta inattesa");
                File.WriteAllText(file, text);
                _mem = arr; _memAt = DateTime.UtcNow;
                return (_mem, _memAt, "");
            }
            catch (Exception ex)
            {
                if (File.Exists(file))
                {
                    _mem = JsonNode.Parse(File.ReadAllText(file)) as JsonArray; _memAt = File.GetLastWriteTimeUtc(file);
                    if (_mem != null) return (_mem, _memAt, "");
                }
                return (null, DateTime.UtcNow, $"Egman non raggiungibile: {ex.Message}");
            }
        }
        finally { Gate.Release(); }
    }
}

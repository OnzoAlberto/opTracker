using System.Text.Json.Nodes;

namespace OpTracker.Api.Services;

/// <summary>Top decks: meta dei tornei da Egman Deck Builder (JSON pubblico usato dalla loro pagina), in cache su disco.</summary>
public class TopService
{
    private readonly IWebHostEnvironment _env;
    private readonly IHttpClientFactory _f;
    private readonly TopDecksSource _ext;
    public TopService(IWebHostEnvironment env, IHttpClientFactory f, TopDecksSource ext) { _env = env; _f = f; _ext = ext; }

    const string Url = "https://deckbuilder.egmanevents.com/api/tournaments/optcg";
    readonly SemaphoreSlim Gate = new(1, 1);
    JsonArray? _mem;
    DateTime _memAt;
    DateTime _failedAt; // ultimo tentativo fallito di scaricare Egman: per 2 minuti non si riprova

    /// <summary>classifica dei leader (set e dimensione evento filtrabili)</summary>
    public async Task<(object? data, string err)> MetaAsync(string set, string? sizeArg, bool refresh)
    {
        {
            var (all, at, err) = await Load(refresh);
            if (all == null) return (null, err);
            var sets = all.Select(t => Str(t, "set_group")).Where(s => s != "").Distinct()
                .OrderByDescending(s => s, StringComparer.Ordinal).ToList();
            if (!sets.Contains(set)) set = sets.FirstOrDefault() ?? "";
            var size = Size(sizeArg);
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
                    if (Cards(p).Count > 0) r.Decks++;
                    if (r.Colors.Count == 0 && p["deck_colors"] is JsonArray cs) r.Colors = cs.Select(v => v?.ToString() ?? "").ToList();
                }
            }
            var players = rows.Values.Sum(r => r.Players);
            var cut = rows.Values.Sum(r => r.TopCut);
            var list = rows.Values.Where(r => r.Players > 0 || r.TopCut > 0).OrderByDescending(r => r.Players).ThenByDescending(r => r.TopCut)
                .Select(r => new
                {
                    code = r.Code, colors = r.Colors, decks = r.Decks, players = r.Players, events = r.Events, wins = r.Wins, topCut = r.TopCut, last = r.Last,
                    share = players == 0 ? 0 : 100.0 * r.Players / players,
                    topCutShare = cut == 0 ? 0 : 100.0 * r.TopCut / cut,
                    conversion = r.Players == 0 || cut == 0 ? 0 : (100.0 * r.TopCut / cut) / (100.0 * r.Players / players),
                }).ToList();
            return (new { fetchedAt = at, sets, set, size, events = ev.Count, players, rows = list }, "");
        }
    }

    /// <summary>carte più giocate e liste dei tornei per un leader</summary>
    public async Task<(object? data, string err)> DecksAsync(string set, string? sizeArg, string leader)
    {
        {
            var (all, at, err) = await Load(false);
            if (all == null) return (null, err);
            var ev = Filter(all, set, Size(sizeArg));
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
                        place, player = Str(p, "player_name"), text, source = "egman",
                    }, cards));
                }
            await AddExternal(all, set, sizeArg, leader, res);
            var n = res.Count;
            var core = res.SelectMany(r => r.cards).GroupBy(k => k.Key)
                .Select(g => new { code = g.Key, pct = 100.0 * g.Count() / Math.Max(1, n), qty = (int)Math.Round(g.Average(k => (double)k.Value)) })
                .Where(x => x.code != leader).OrderByDescending(x => x.pct).ThenBy(x => x.code).Take(24).ToList();
            var results = res.OrderBy(r => r.place).ThenByDescending(r => r.date).Take(40).Select(r => r.item).ToList();
            return (new { fetchedAt = at, decks = n, core, results }, "");
        }
    }

    /// <summary>tornei grandi più recenti con il leader del vincitore (dai dati di Egman)</summary>
    public async Task<IReadOnlyList<object>> RecentAsync(int max = 20)
    {
        var (all, _, _) = await Load(false);
        if (all == null) return Array.Empty<object>();
        return all.OfType<JsonObject>()
            .Where(t => Str(t, "event_type") == "Large Official Event" && Str(t, "start_date") != "")
            .OrderByDescending(t => Str(t, "start_date"), StringComparer.Ordinal)
            .Take(max)
            .Select(t => (object)new
            {
                date = Str(t, "start_date"), name = Str(t, "tournament_name"), players = Int(t, "player_count"),
                winner = Arr(t, "tournament_results").Where(p => Int(p, "placement") == 1).Select(p => Str(p, "deck_type")).FirstOrDefault() ?? "",
            }).ToList();
    }

    /// <summary>in quante liste dei tornei compare una carta e con quali leader (solo liste complete di Egman)</summary>
    public async Task<(object? data, string err)> CardUsageAsync(string set, string? sizeArg, string code)
    {
        var (all, at, err) = await Load(false);
        if (all == null) return (null, err);
        var sets = all.Select(t => Str(t, "set_group")).Where(s => s != "").Distinct().OrderByDescending(s => s, StringComparer.Ordinal).ToList();
        if (!sets.Contains(set)) set = sets.FirstOrDefault() ?? "";
        var total = 0;
        var byLeader = new Dictionary<string, (int decks, int withCard)>();
        foreach (var t in Filter(all, set, Size(sizeArg)))
            foreach (var p in Arr(t, "tournament_results"))
            {
                var leader = Str(p, "deck_type");
                var cards = Cards(p);
                if (leader == "" || cards.Count == 0) continue;
                total++;
                var cur = byLeader.GetValueOrDefault(leader);
                byLeader[leader] = (cur.decks + 1, cur.withCard + (cards.ContainsKey(code) && leader != code ? 1 : 0));
            }
        var with = byLeader.Where(k => k.Key != code).Sum(k => k.Value.withCard);
        var leaders = byLeader.Where(k => k.Value.withCard > 0).OrderByDescending(k => k.Value.withCard).ThenBy(k => k.Key, StringComparer.Ordinal).Take(12)
            .Select(k => new { code = k.Key, decks = k.Value.withCard, of = k.Value.decks, pct = 100.0 * k.Value.withCard / k.Value.decks }).ToList();
        return (new { fetchedAt = at, set, sets, total, decks = with, pct = total == 0 ? 0 : 100.0 * with / total, leaders }, "");
    }

    /// <summary>
    /// Aggiunge le liste di onepiecetopdecks.com (formato inglese) per l'espansione attuale e la precedente, senza doppioni:
    /// una lista è doppia se ha le stesse carte di una di Egman o lo stesso giocatore nello stesso giorno.
    /// </summary>
    async Task AddExternal(JsonArray all, string set, string? sizeArg, string leader, List<(string date, int place, object item, Dictionary<string, int> cards)> res)
    {
        var sets = all.Select(t => Str(t, "set_group")).Where(s => s != "").Distinct().OrderByDescending(s => s, StringComparer.Ordinal).ToList();
        var key = set != "" ? set : sets.FirstOrDefault() ?? "";
        if (Size(sizeArg) == "small" || key == "" || !sets.Take(2).Contains(key)) return;

        var sigs = new HashSet<string>(res.Select(r => Sig(leader, r.cards)));
        var people = new HashSet<string>(res.Select(r => $"{((dynamic)r.item).player}|{r.date}".ToLowerInvariant()));
        foreach (var d in await _ext.GetAsync(key))
        {
            if (d.Leader != leader || !sigs.Add(Sig(leader, d.Cards)) || !people.Add($"{d.Player}|{d.Date}".ToLowerInvariant())) continue;
            var text = string.Join("\n", d.Cards.Select(k => $"{k.Value}x{k.Key}"));
            res.Add((d.Date, d.Place, new { tournament = d.Tournament, date = d.Date, players = 0, place = d.Place, player = d.Player, text, source = "topdecks" }, d.Cards));
        }
    }

    static string Sig(string leader, Dictionary<string, int> cards) =>
        string.Join(",", cards.Where(k => k.Key != leader).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}:{k.Value}"));

    class Row { public string Code = ""; public List<string> Colors = new(); public int Players, Events, Wins, TopCut, Decks; public string Last = ""; }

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

    static string Str(JsonNode? n, string k) => n?[k]?.ToString().Trim() ?? "";
    static int Int(JsonNode? n, string k) => int.TryParse(n?[k]?.ToString(), out var v) ? v : 0;
    static IEnumerable<JsonNode> Arr(JsonNode n, string k) => n[k] is JsonArray a ? a.OfType<JsonNode>() : Enumerable.Empty<JsonNode>();

    async Task<(JsonArray? data, DateTime at, string err)> Load(bool refresh)
    {
        await Gate.WaitAsync();
        try
        {
            var dir = Path.Combine(_env.ContentRootPath, "data", "stats");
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
            if (DateTime.UtcNow - _failedAt < TimeSpan.FromMinutes(2) && !refresh)
            {
                // Egman non risponde da poco: si usa la copia su disco (anche vecchia) senza riprovare a ogni richiesta
                if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonArray stale) { _mem = stale; _memAt = File.GetLastWriteTimeUtc(file); return (_mem, _memAt, ""); }
                return (null, DateTime.UtcNow, "Egman unreachable (retrying shortly)");
            }
            try
            {
                var http = _f.CreateClient();
                http.Timeout = TimeSpan.FromSeconds(60);
                using var req = new HttpRequestMessage(HttpMethod.Get, Url);
                req.Headers.UserAgent.ParseAdd("OpTracker/1.0 (uso personale; cache locale)");
                using var r = await http.SendAsync(req);
                r.EnsureSuccessStatusCode();
                var text = await r.Content.ReadAsStringAsync();
                var arr = JsonNode.Parse(text) as JsonArray ?? throw new Exception("unexpected response");
                File.WriteAllText(file, text);
                _mem = arr; _memAt = DateTime.UtcNow;
                return (_mem, _memAt, "");
            }
            catch (Exception ex)
            {
                _failedAt = DateTime.UtcNow;
                if (File.Exists(file))
                {
                    _mem = JsonNode.Parse(File.ReadAllText(file)) as JsonArray; _memAt = File.GetLastWriteTimeUtc(file);
                    if (_mem != null) return (_mem, _memAt, "");
                }
                return (null, DateTime.UtcNow, $"Egman unreachable: {ex.Message}");
            }
        }
        finally { Gate.Release(); }
    }
}

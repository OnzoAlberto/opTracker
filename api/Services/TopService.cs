using OpTracker.Api.Persistence;
using System.Text.Json.Nodes;

namespace OpTracker.Api.Services;

/// <summary>Top decks: meta dei tornei da Egman Deck Builder (JSON pubblico usato dalla loro pagina), in cache su disco.</summary>
public class TopService
{
    private readonly IWebHostEnvironment _env;
    private readonly IHttpClientFactory _f;
    private readonly TopDecksSource _ext;
    private readonly Db? _db;
    public TopService(IWebHostEnvironment env, IHttpClientFactory f, TopDecksSource ext, Db? db = null) { _env = env; _f = f; _ext = ext; _db = db; }

    const string CacheKey = "egman-tournaments.json";
    /// <summary>quanto resta valida la copia dei tornei prima di riscaricarla</summary>
    static readonly TimeSpan Ttl = TimeSpan.FromHours(26);

    // la copia sta nel database (sopravvive a deploy e riavvii); senza database, in un file
    string? ReadCache(out DateTime at)
    {
        if (_db != null)
        {
            var text = _db.LoadShared(CacheKey);
            at = _db.SharedUpdated(CacheKey) ?? DateTime.MinValue;
            return text;
        }
        var file = Path.Combine(_env.ContentRootPath, "data", "stats", CacheKey);
        at = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue;
        return File.Exists(file) ? File.ReadAllText(file) : null;
    }

    void WriteCache(string text)
    {
        if (_db != null) { _db.SaveShared(CacheKey, text); return; }
        var dir = Path.Combine(_env.ContentRootPath, "data", "stats");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, CacheKey), text);
    }

    JsonArray? ParseCache(out DateTime at)
    {
        try { return JsonNode.Parse(ReadCache(out at) ?? "") as JsonArray; }
        catch { at = DateTime.MinValue; return null; }
    }

    /// <summary>scarica i tornei subito (all'avvio del server), senza aspettare la prima visita; se Egman non risponde resta la copia salvata</summary>
    public async Task<bool> WarmAsync()
    {
        var (all, _, _) = await Load(true);
        if (all == null) return false;
        // anche le liste del set più recente (una sola volta: la copia vale 26 ore)
        var latest = all.Select(t => Str(t, "set_group")).Where(s => s != "").OrderByDescending(s => s, StringComparer.Ordinal).FirstOrDefault();
        if (latest != null) await _ext.GetAsync(latest);
        return true;
    }

    /// <summary>copia dei tornei caricata a mano dall'amministratore (quando Egman blocca il server)</summary>
    public (bool ok, string err, int count) Import(string json)
    {
        JsonArray? arr;
        try { arr = JsonNode.Parse(json) as JsonArray; } catch { return (false, "Invalid JSON.", 0); }
        if (arr == null || arr.Count == 0 || arr.Any(t => t is not JsonObject)) return (false, "Expected a non-empty array of tournaments.", 0);
        if (!arr.Any(t => Str(t, "set_group") != "" && t?["tournament_results"] is JsonArray)) return (false, "This does not look like the Egman tournaments file.", 0);
        WriteCache(json);
        _mem = arr; _memAt = DateTime.UtcNow; _failedAt = default;
        return (true, "", arr.Count);
    }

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
            // liste già contate per ogni leader (firma delle carte e giocatore/giorno): servono a non contare due volte quelle di onepiecetopdecks
            var sigs = new Dictionary<string, HashSet<string>>();
            var people = new Dictionary<string, HashSet<string>>();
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
                    var pc = Cards(p);
                    if (pc.Count > 0)
                    {
                        r.Decks++;
                        (sigs.TryGetValue(code, out var sg) ? sg : sigs[code] = new()).Add(Sig(code, pc));
                        (people.TryGetValue(code, out var pp) ? pp : people[code] = new()).Add($"{Str(p, "player_name")}|{Str(t, "start_date")}".ToLowerInvariant());
                    }
                    if (r.Colors.Count == 0 && p["deck_colors"] is JsonArray cs) r.Colors = cs.Select(v => v?.ToString() ?? "").ToList();
                }
            }
            // anche le liste di onepiecetopdecks contano: la classifica deve contare le stesse liste che poi si aprono
            if (ExternalKey(all, set, sizeArg) is { } extKey)
                foreach (var d in await _ext.GetAsync(extKey))
                {
                    if (!rows.TryGetValue(d.Leader, out var r)) continue;
                    var sg = sigs.TryGetValue(d.Leader, out var a) ? a : sigs[d.Leader] = new();
                    var pp = people.TryGetValue(d.Leader, out var b) ? b : people[d.Leader] = new();
                    if (sg.Add(Sig(d.Leader, d.Cards)) && pp.Add($"{d.Player}|{d.Date}".ToLowerInvariant())) r.Decks++;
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
        var key = ExternalKey(all, set, sizeArg);
        if (key == null) return;

        var sigs = new HashSet<string>(res.Select(r => Sig(leader, r.cards)));
        var people = new HashSet<string>(res.Select(r => $"{((dynamic)r.item).player}|{r.date}".ToLowerInvariant()));
        foreach (var d in await _ext.GetAsync(key))
        {
            if (d.Leader != leader || !sigs.Add(Sig(leader, d.Cards)) || !people.Add($"{d.Player}|{d.Date}".ToLowerInvariant())) continue;
            var text = string.Join("\n", d.Cards.Select(k => $"{k.Value}x{k.Key}"));
            res.Add((d.Date, d.Place, new { tournament = d.Tournament, date = d.Date, players = 0, place = d.Place, player = d.Player, text, source = "topdecks" }, d.Cards));
        }
    }

    /// <summary>il set per cui si usano le liste di onepiecetopdecks (espansione attuale o precedente, mai per gli eventi piccoli); null se non si usano</summary>
    static string? ExternalKey(JsonArray all, string set, string? sizeArg)
    {
        var sets = all.Select(t => Str(t, "set_group")).Where(s => s != "").Distinct().OrderByDescending(s => s, StringComparer.Ordinal).ToList();
        var key = set != "" ? set : sets.FirstOrDefault() ?? "";
        return Size(sizeArg) == "small" || key == "" || !sets.Take(2).Contains(key) ? null : key;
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
            var fresh = _mem != null && DateTime.UtcNow - _memAt < Ttl;
            if (fresh && !refresh) return (_mem, _memAt, "");
            if (!refresh)
            {
                var c = ParseCache(out var cachedAt);
                if (c != null && DateTime.UtcNow - cachedAt < Ttl) { _mem = c; _memAt = cachedAt; return (_mem, _memAt, ""); }
            }
            if (DateTime.UtcNow - _failedAt < TimeSpan.FromHours(1) && !refresh)
            {
                // Egman non risponde da poco: si usa la copia salvata (anche vecchia) senza riprovare a ogni richiesta
                var stale = ParseCache(out var staleAt);
                if (stale != null) { _mem = stale; _memAt = staleAt; return (_mem, _memAt, ""); }
                return (null, DateTime.UtcNow, "Egman unreachable (retrying within the hour)");
            }
            try
            {
                var http = _f.CreateClient();
                http.Timeout = TimeSpan.FromSeconds(60);
                using var req = new HttpRequestMessage(HttpMethod.Get, Url);
                // intestazioni da browser: alcuni server rifiutano (403) i client che non lo sembrano
                req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36");
                req.Headers.Accept.ParseAdd("application/json, text/plain, */*");
                req.Headers.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
                req.Headers.Referrer = new Uri("https://deckbuilder.egmanevents.com/");
                using var r = await http.SendAsync(req);
                r.EnsureSuccessStatusCode();
                var text = await r.Content.ReadAsStringAsync();
                var arr = JsonNode.Parse(text) as JsonArray ?? throw new Exception("unexpected response");
                WriteCache(text);
                _mem = arr; _memAt = DateTime.UtcNow;
                return (_mem, _memAt, "");
            }
            catch (Exception ex)
            {
                _failedAt = DateTime.UtcNow;
                var old = ParseCache(out var oldAt);
                if (old != null) { _mem = old; _memAt = oldAt; return (_mem, _memAt, ""); }
                return (null, DateTime.UtcNow, $"Egman unreachable: {ex.Message}");
            }
        }
        finally { Gate.Release(); }
    }
}

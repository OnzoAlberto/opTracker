using System.Text.Json;
using System.Text.RegularExpressions;
using OpTracker.Api.Persistence;
using OpTracker.Api.Models;

namespace OpTracker.Api.Services;

/// <summary>sincronizza i prezzi da CardTrader (API v2)</summary>
public class CardTraderService
{
    private readonly Db _db;
    private readonly IHttpClientFactory _f;
    private readonly IConfiguration _cfg;

    public CardTraderService(Db db, IHttpClientFactory f, IConfiguration cfg) { _db = db; _f = f; _cfg = cfg; }

    public const string AuditKey = "cardtrader-audit.json";

    public bool HasToken => !string.IsNullOrWhiteSpace(_cfg["CardTrader:Token"]);

    public async Task<object> SyncAsync()
    {
        var http = _f.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", _cfg["CardTrader:Token"]!.Trim());
        var baseUrl = (Environment.GetEnvironmentVariable("CARDTRADER_API_BASE") ?? "https://api.cardtrader.com/api/v2/").TrimEnd('/') + "/";
        return await Sync(_db, http, baseUrl);
    }

    static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static List<JsonElement> Arr(JsonElement e, string what)
    {
        if (e.ValueKind == JsonValueKind.Array) return e.EnumerateArray().ToList();
        if (e.ValueKind == JsonValueKind.Object)
        {
            if (e.TryGetProperty("array", out var a) && a.ValueKind == JsonValueKind.Array) return a.EnumerateArray().ToList();
            foreach (var p in e.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.Array) return p.Value.EnumerateArray().ToList();
        }
        var raw = e.GetRawText();
        throw new Exception($"Unexpected response from CardTrader ({what}): {(raw.Length > 200 ? raw[..200] : raw)}");
    }

    static Match FindCode(JsonElement bp, string name)
    {
        var m = CodeRx.Match(name);
        if (m.Success) return m;
        if (bp.TryGetProperty("fixed_properties", out var fp) && fp.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in new[] { "collector_number", "number", "card_number", "code" })
                if (fp.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String)
                {
                    m = CodeRx.Match(v.GetString() ?? "");
                    if (m.Success) return m;
                }
            foreach (var p in fp.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String)
                {
                    m = CodeRx.Match(p.Value.GetString() ?? "");
                    if (m.Success) return m;
                }
        }
        return Match.Empty;
    }

    static async Task<JsonElement> Get(HttpClient http, string url)
    {
        for (var i = 0; i < 4; i++)
        {
            using var res = await http.GetAsync(url);
            if ((int)res.StatusCode == 429) { await Task.Delay(2500); continue; }
            if (!res.IsSuccessStatusCode)
            {
                var hint = (int)res.StatusCode is 401 or 403 ? " (invalid or unauthorized token)" : "";
                throw new Exception($"CardTrader {(int)res.StatusCode}{hint}: {url[(url.IndexOf("/v2/", StringComparison.Ordinal) + 1)..]}");
            }
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            return doc.RootElement.Clone();
        }
        throw new Exception("CardTrader: too many requests (429), try again shortly.");
    }

    static double? BestPrice(JsonElement products)
    {
        var list = new List<(int cents, string cond, string lang)>();
        foreach (var p in products.EnumerateArray())
        {
            if (!p.TryGetProperty("price", out var price) || Str(price, "currency") != "EUR") continue;
            if (!price.TryGetProperty("cents", out var c) || c.ValueKind != JsonValueKind.Number) continue;
            var cond = "";
            var lang = "";
            if (p.TryGetProperty("properties_hash", out var ph) && ph.ValueKind == JsonValueKind.Object)
                foreach (var prop in ph.EnumerateObject())
                {
                    if (prop.Name == "condition" && prop.Value.ValueKind == JsonValueKind.String) cond = prop.Value.GetString() ?? "";
                    else if (prop.Name.EndsWith("language") && prop.Value.ValueKind == JsonValueKind.String) lang = prop.Value.GetString() ?? "";
                }
            list.Add((c.GetInt32(), cond, lang));
        }
        if (list.Count == 0) return null;
        // solo carte in inglese: se esistono offerte con la lingua indicata ma nessuna inglese, il prezzo non c'è (niente ripiego su giapponese e altre)
        if (list.Any(x => x.lang != ""))
        {
            list = list.Where(x => x.lang.Equals("en", StringComparison.OrdinalIgnoreCase) || x.lang.Equals("english", StringComparison.OrdinalIgnoreCase)).ToList();
            if (list.Count == 0) return null;
        }
        if (list.Any(x => x.cond is "Near Mint" or "Mint")) list = list.Where(x => x.cond is "Near Mint" or "Mint").ToList();
        return list.Min(x => x.cents) / 100.0;
    }

    static readonly Regex ExpKey = new(@"\b(OP|EB|ST|PRB)\s*-?\s*(\d{1,2})\b", RegexOptions.IgnoreCase);
    static readonly Regex CodeRx = new(@"\b([A-Za-z]{1,4}\d{0,2})-(\d{2,3})[a-z]?\b");
    static readonly Regex RarityOnly = new(@"^\s*(common|uncommon|rare|super rare|secret rare|leader|don!*)\s*$", RegexOptions.IgnoreCase);
    static readonly Regex AltRx = new(@"\b(alt(ernate)?|parallel|manga|special|sp|full art|wanted|textured)\b", RegexOptions.IgnoreCase);

    static string? SetKey(string name, string code)
    {
        if (name.Contains("promo", StringComparison.OrdinalIgnoreCase)) return "P";
        var m = ExpKey.Match(name + " " + code);
        return m.Success ? m.Groups[1].Value.ToUpper() + int.Parse(m.Groups[2].Value).ToString("00") : null;
    }

    static int Num(string id) => int.TryParse(Regex.Match(id, @"(\d+)$").Value, out var n) ? n : 0;

    private static async Task<object> Sync(Db db, HttpClient http, string baseUrl)
    {
        var games = await Get(http, baseUrl + "games");
        int? gameId = null;
        var gameNames = new List<string>();
        foreach (var g in Arr(games, "games"))
        {
            var n = Str(g, "display_name") ?? Str(g, "name") ?? "";
            gameNames.Add(n);
            if (n.Contains("one piece", StringComparison.OrdinalIgnoreCase) || (Str(g, "name") ?? "").Contains("one piece", StringComparison.OrdinalIgnoreCase))
                gameId = g.GetProperty("id").GetInt32();
        }
        if (gameId == null)
            throw new Exception("One Piece game not found on CardTrader. Available games: " + string.Join(", ", gameNames.Take(30)));

        var catalog = db.Catalog().Where(c => c.CardImageId != null && c.CardSetId != null).ToList();
        var idsByCode = catalog.GroupBy(c => c.CardSetId!).ToDictionary(g => g.Key.ToUpper(), g => g.Select(c => c.CardImageId!).Distinct().ToList());

        var catalogPrice = catalog.GroupBy(c => c.CardImageId!).ToDictionary(g => g.Key, g => g.First().MarketPrice);
        var setNameById = catalog.GroupBy(c => c.CardImageId!).ToDictionary(g => g.Key, g => g.First().SetName);
        var audit = new List<string>();
        var noCodeList = new List<string>();
        var missing = new List<string>();
        var prices = new Dictionary<string, double>();
        var blueprintIds = new Dictionary<string, int>();
        int blueprints = 0, noCode = 0, noExpKey = 0, altMismatch = 0, notInCatalog = 0;
        var sample = new List<string>();
        var debug = new List<string>();

        // raggruppa per codice carta su TUTTE le espansioni: una ristampa può stare in un set diverso da quello della carta (es. OP09-118 WANTED in OP-13)
        var byCode = new Dictionary<string, List<(int id, bool alt, double? price, string kind, string exp)>>();
        var expansions = await Get(http, baseUrl + "expansions");
        foreach (var ex in Arr(expansions, "expansions"))
        {
            if (!ex.TryGetProperty("game_id", out var gid) || gid.ValueKind != JsonValueKind.Number || gid.GetInt32() != gameId) continue;
            var expId = ex.GetProperty("id").GetInt32();
            var key = SetKey(Str(ex, "name") ?? "", Str(ex, "code") ?? "");
            if (key == null) { noExpKey++; continue; }

            var bps = await Get(http, $"{baseUrl}blueprints/export?expansion_id={expId}");
            await Task.Delay(120);
            var products = await Get(http, $"{baseUrl}marketplace/products?expansion_id={expId}");
            await Task.Delay(120);

            foreach (var bp in Arr(bps, "blueprints"))
            {
                blueprints++;
                var name = Str(bp, "name") ?? "";
                var version = Str(bp, "version") ?? "";
                if (debug.Count < 6) debug.Add(bp.GetRawText());
                var m = FindCode(bp, name);
                if (!m.Success) { noCode++; if (sample.Count < 6) sample.Add($"{name} | {version} | {key}"); if (noCodeList.Count < 400) noCodeList.Add($"{name} | {version} | {Str(ex, "name")}"); continue; }
                var prefix = m.Groups[1].Value.ToUpper();
                var code = prefix + "-" + m.Groups[2].Value;
                var bpId = bp.GetProperty("id").GetInt32();
                double? price = products.ValueKind == JsonValueKind.Object && products.TryGetProperty(bpId.ToString(), out var arr) && arr.ValueKind == JsonValueKind.Array ? BestPrice(arr) : null;
                // "Secret Rare", "Leader"... sono solo la rarità della carta base, non una versione alternativa
                if (code == "OP09-118" && products.ValueKind == JsonValueKind.Object && products.TryGetProperty(bpId.ToString(), out var dbgArr) && dbgArr.ValueKind == JsonValueKind.Array) debug.Add("{\"bp\":" + bpId + ",\"products\":" + string.Join(",", dbgArr.EnumerateArray().Take(4).Select(e => e.GetRawText())).Insert(0, "[") + "]}"); // diagnostica temporanea: lingua delle offerte
                var alt = (version != "" && !RarityOnly.IsMatch(version)) || AltRx.IsMatch(name);
                if (!byCode.TryGetValue(code, out var l)) byCode[code] = l = new();
                // tipo di versione: p = parallela (_pN), r = ristampa (_rN), pm = promo (_pmN), come negli id del catalogo
                var kind = key == "P" ? "pm" : Regex.IsMatch(version + " " + name, "reprint", RegexOptions.IgnoreCase) ? "r" : "p";
                l.Add((bpId, alt || kind != "p", price, kind, Str(ex, "name") ?? ""));
            }

        }

        foreach (var (code, list) in byCode)
        {
            if (!idsByCode.TryGetValue(code, out var ids)) { notInCatalog++; if (missing.Count < 400) missing.Add(code); continue; }
            var baseId = ids.FirstOrDefault(i => i.ToUpper() == code);
            var basePrices = list.Where(x => !x.alt && x.price != null).Select(x => x.price!.Value).ToList();
            if (baseId != null && basePrices.Count > 0) prices[baseId] = basePrices.Min();
            if (baseId != null && list.Where(x => !x.alt).OrderBy(x => x.price ?? double.MaxValue).ThenBy(x => x.id).FirstOrDefault() is { id: > 0 } bb) blueprintIds[baseId] = bb.id;
            foreach (var kind in new[] { "p", "r", "pm" })
            {
                var cats = ids.Where(i => Regex.IsMatch(i, "_" + kind + @"\d+$")).OrderBy(Num)
                    .Select(id => new CatalogVersion(id, setNameById.GetValueOrDefault(id), double.TryParse(catalogPrice.GetValueOrDefault(id), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null)).ToList();
                var bps = list.Where(x => x.alt && x.kind == kind).Select(x => new Blueprint(x.id, x.exp, x.price)).ToList();
                if (cats.Count == 0 && bps.Count == 0) continue;
                var res = CardTraderMatcher.Match(cats, bps, bySet: kind != "pm");
                foreach (var a in res.Assigned)
                {
                    if (a.Price != null) prices[a.ImageId] = a.Price.Value;
                    blueprintIds[a.ImageId] = a.BlueprintId;
                }
                if (res.Issues.Count > 0) altMismatch++;
                foreach (var issue in res.Issues) if (audit.Count < 500) audit.Add($"{code} [{kind}] {issue}");
            }
        }

        // rapporto dell'ultima sincronizzazione: anomalie di abbinamento, blueprint senza codice, codici non presenti nel catalogo (si scarica dal menu)
        try { db.SaveShared(AuditKey, JsonSerializer.Serialize(new { at = DateTime.UtcNow, issues = audit, noCode = noCodeList, notInCatalog = missing })); } catch { }
        try { File.WriteAllText(Path.Combine(db.Dir, "cardtrader-debug.json"), "[" + string.Join(",\n", debug) + "]"); } catch { }
        db.SavePrices(new PricesFile { UpdatedAt = DateTime.UtcNow, Currency = "EUR", Prices = prices, Blueprints = blueprintIds });
        return new { matched = prices.Count, blueprints, noCode, noExpKey, altMismatch, notInCatalog, issues = audit.Count, issueSample = audit.Take(15), sample };
    }
}

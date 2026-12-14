using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5080");
// accetta solo richieste destinate a localhost (difesa da DNS rebinding); per l'hosting: Security:AllowedHosts
builder.Configuration["AllowedHosts"] = builder.Configuration["Security:AllowedHosts"] ?? "localhost;127.0.0.1";
builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = 1_000_000; // 1 MB; il solo import del catalogo ha un limite più alto (vedi sotto)
    o.Limits.MaxRequestHeadersTotalSize = 16_384;
    o.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddSingleton<Db>();
builder.Services.AddSingleton<AuthService>();
builder.Services.AddHttpClient();
builder.Services.ConfigureHttpClientDefaults(b => b.ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(30)));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "local",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 1200, Window = TimeSpan.FromMinutes(1) }));
    // operazioni che chiamano servizi esterni o riscrivono il catalogo
    o.AddFixedWindowLimiter("heavy", x => { x.PermitLimit = 6; x.Window = TimeSpan.FromMinutes(1); });
});
var app = builder.Build();

app.UseExceptionHandler(e => e.Run(async ctx =>
{
    ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await ctx.Response.WriteAsJsonAsync(new { title = "Errore interno", detail = "Errore interno del server. Controlla il terminale dell'API." });
}));
app.UseRateLimiter();
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    h["Cache-Control"] = "no-store";
    if (ctx.Request.Path.StartsWithSegments("/api/catalog/import-json"))
    {
        var f = ctx.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (f is { IsReadOnly: false }) f.MaxRequestBodySize = 50_000_000;
    }
    await next();
});
app.Services.GetRequiredService<Db>(); // collega subito il database e stampa l'esito
var auth = app.Services.GetRequiredService<AuthService>();
Console.WriteLine(auth.Enabled
    ? $"[auth] login attivo (Supabase){(string.IsNullOrEmpty(auth.OwnerEmail) ? ", nessun amministratore: imposta Security__OwnerEmail" : "")}"
    : "[auth] login NON attivo: modalità locale a utente singolo");

// tutte le API richiedono un utente valido (tranne la configurazione pubblica del login)
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path;
    if (!p.StartsWithSegments("/api") || p.StartsWithSegments("/api/auth/config")) { await next(); return; }
    if (!auth.Enabled)
    {
        ctx.Items["who"] = new Identity(Db.Local, null, true);
        await next();
        return;
    }
    var h = ctx.Request.Headers.Authorization.ToString();
    var who = h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? await auth.Validate(h[7..].Trim(), ctx.RequestAborted) : null;
    if (who == null)
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await ctx.Response.WriteAsJsonAsync(new { title = "Non autorizzato", detail = "Accesso richiesto." });
        return;
    }
    ctx.Items["who"] = who;
    await next();
});

var api = app.MapGroup("/api");

api.MapGet("/auth/config", (AuthService a) => new { enabled = a.Enabled, url = a.Url, anonKey = a.AnonKey });
api.MapGet("/me", (HttpContext c, AuthService a) => new { email = c.Who().Email, owner = a.IsOwner(c.Who()), authEnabled = a.Enabled });
api.MapStats();
api.MapTop();

api.MapGet("/catalog", (Db db) => db.Catalog());

api.MapGet("/meta", (Db db) => db.Meta());

api.MapPost("/catalog/import", async (Db db, IHttpClientFactory f, HttpContext ctx, AuthService a) =>
{
    if (!a.IsOwner(ctx.Who())) return Results.Problem("Operazione riservata all'amministratore.", statusCode: 403);
    var http = f.CreateClient();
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
    if (all.Count == 0) return Results.Problem(string.Join(" | ", errors), statusCode: 502);
    return Results.Ok(new { count = db.Merge(all), counts, errors });
}).RequireRateLimiting("heavy");

api.MapPost("/catalog/import-json", (Db db, JsonElement items, HttpContext c, AuthService a) =>
{
    if (!a.IsOwner(c.Who())) return Results.Problem("Operazione riservata all'amministratore.", statusCode: 403);
    var list = new List<CardRow>();
    if (items.ValueKind == JsonValueKind.Array)
        foreach (var e in items.EnumerateArray())
            if (e.ValueKind == JsonValueKind.Object) list.Add(CardRow.From(e));
    return Results.Ok(new { count = db.Merge(list) });
}).RequireRateLimiting("heavy");

api.MapGet("/collection", (Db db, HttpContext c, AuthService a) => c.Me(db, a).Collection());

api.MapPut("/collection/{imageId}", (Db db, string imageId, QtyBody body, HttpContext c, AuthService a) =>
{
    if (!Check.ImageId(imageId) || !Check.Qty(body.Qty)) return Check.Bad("Dati non validi.");
    c.Me(db, a).SetQty(imageId, body.Qty);
    return Results.NoContent();
});

api.MapPost("/collection/import", (Db db, Dictionary<string, int> data, HttpContext c, AuthService a) =>
{
    if (data.Count > Check.MaxEntries || data.Any(kv => !Check.ImageId(kv.Key) || !Check.Qty(kv.Value))) return Check.Bad("Dati non validi.");
    c.Me(db, a).ReplaceCollection(data);
    return Results.NoContent();
});

api.MapGet("/wishlist", (Db db, HttpContext c, AuthService a) => c.Me(db, a).Wishlist());

api.MapPut("/wishlist/{imageId}", (Db db, string imageId, QtyBody body, HttpContext c, AuthService a) =>
{
    if (!Check.ImageId(imageId) || !Check.Qty(body.Qty)) return Check.Bad("Dati non validi.");
    c.Me(db, a).SetWanted(imageId, body.Qty);
    return Results.NoContent();
});

api.MapGet("/holdings", (Db db, HttpContext c, AuthService a) => c.Me(db, a).Holdings());

api.MapPut("/holdings/{imageId}", (Db db, string imageId, HoldingRow h, HttpContext c, AuthService a) =>
{
    if (!Check.ImageId(imageId) || Check.Holding(h) is { } err) return Check.Bad(Check.Holding(h) ?? "Dati non validi.");
    c.Me(db, a).SetHolding(imageId, h);
    return Results.NoContent();
});

api.MapPost("/holdings/bulk", (Db db, Dictionary<string, HoldingRow> data, HttpContext c, AuthService a) =>
{
    if (data.Count > Check.MaxEntries || data.Any(kv => !Check.ImageId(kv.Key) || Check.Holding(kv.Value) != null)) return Check.Bad("Dati non validi.");
    c.Me(db, a).AddHoldings(data);
    return Results.NoContent();
});

api.MapGet("/snapshots", (Db db, HttpContext c, AuthService a) => c.Me(db, a).Snapshots());

api.MapPut("/snapshots/{date}", (Db db, string date, SnapshotRow s, HttpContext c, AuthService a) =>
{
    s.Date = date;
    if (Check.Snapshot(s) is { } err) return Check.Bad(err);
    c.Me(db, a).UpsertSnapshot(s);
    return Results.NoContent();
});

api.MapGet("/decks", (Db db, HttpContext c, AuthService a) => c.Me(db, a).Decks());

api.MapPut("/decks/{id}", (Db db, string id, DeckRow d, HttpContext c, AuthService a) =>
{
    d.Id = id;
    if (!Check.DeckId(id)) return Check.Bad("Identificativo non valido.");
    if (Check.Deck(d) is { } err) return Check.Bad(err);
    if (c.Me(db, a).Decks().Count >= 500 && !c.Me(db, a).Decks().Any(x => x.Id == id)) return Check.Bad("Troppi mazzi salvati (max 500).");
    c.Me(db, a).UpsertDeck(d);
    return Results.NoContent();
});

api.MapDelete("/decks/{id}", (Db db, string id, HttpContext c, AuthService a) =>
{
    if (!Check.DeckId(id)) return Check.Bad("Identificativo non valido.");
    c.Me(db, a).DeleteDeck(id);
    return Results.NoContent();
});

api.MapGet("/prices", (Db db) => db.Prices());

api.MapPost("/prices/cardtrader", async (Db db, IHttpClientFactory f, IConfiguration cfg, HttpContext c, AuthService a) =>
{
    if (!a.IsOwner(c.Who())) return Results.Problem("Operazione riservata all'amministratore.", statusCode: 403);
    var token = cfg["CardTrader:Token"];
    if (string.IsNullOrWhiteSpace(token))
        return Results.Problem("Token CardTrader mancante: aggiungilo in api/appsettings.json (CardTrader > Token) e riavvia il backend.", statusCode: 400);
    var http = f.CreateClient();
    http.DefaultRequestHeaders.Authorization = new("Bearer", token.Trim());
    var baseUrl = (Environment.GetEnvironmentVariable("CARDTRADER_API_BASE") ?? "https://api.cardtrader.com/api/v2/").TrimEnd('/') + "/";
    try
    {
        return Results.Ok(await CardTrader.Sync(db, http, baseUrl));
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message, statusCode: 502);
    }
}).RequireRateLimiting("heavy");

app.Run();

record QtyBody(int Qty);

class PricesFile
{
    [JsonPropertyName("updatedAt")] public DateTime? UpdatedAt { get; set; }
    [JsonPropertyName("currency")] public string Currency { get; set; } = "EUR";
    [JsonPropertyName("prices")] public Dictionary<string, double> Prices { get; set; } = new();
}

static class CardTrader
{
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
        throw new Exception($"Risposta inattesa da CardTrader ({what}): {(raw.Length > 200 ? raw[..200] : raw)}");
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
                var hint = (int)res.StatusCode is 401 or 403 ? " (token non valido o non autorizzato)" : "";
                throw new Exception($"CardTrader {(int)res.StatusCode}{hint}: {url[(url.IndexOf("/v2/", StringComparison.Ordinal) + 1)..]}");
            }
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            return doc.RootElement.Clone();
        }
        throw new Exception("CardTrader: troppe richieste (429), riprova tra poco.");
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
        if (list.Any(x => x.lang == "en")) list = list.Where(x => x.lang == "en").ToList();
        if (list.Any(x => x.cond is "Near Mint" or "Mint")) list = list.Where(x => x.cond is "Near Mint" or "Mint").ToList();
        return list.Min(x => x.cents) / 100.0;
    }

    static readonly Regex ExpKey = new(@"\b(OP|EB|ST|PRB)\s*-?\s*(\d{1,2})\b", RegexOptions.IgnoreCase);
    static readonly Regex CodeRx = new(@"\b([A-Za-z]{1,4}\d{0,2})-(\d{2,3})\b");
    static readonly Regex AltRx = new(@"\b(alt(ernate)?|parallel|manga|special|sp|full art|wanted|textured)\b", RegexOptions.IgnoreCase);

    static string? SetKey(string name, string code)
    {
        if (name.Contains("promo", StringComparison.OrdinalIgnoreCase)) return "P";
        var m = ExpKey.Match(name + " " + code);
        return m.Success ? m.Groups[1].Value.ToUpper() + int.Parse(m.Groups[2].Value).ToString("00") : null;
    }

    static int Num(string id) => int.TryParse(Regex.Match(id, @"(\d+)$").Value, out var n) ? n : 0;

    public static async Task<object> Sync(Db db, HttpClient http, string baseUrl)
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
            throw new Exception("Gioco One Piece non trovato su CardTrader. Giochi disponibili: " + string.Join(", ", gameNames.Take(30)));

        var catalog = db.Catalog().Where(c => c.CardImageId != null && c.CardSetId != null).ToList();
        var idsByCode = catalog.GroupBy(c => c.CardSetId!).ToDictionary(g => g.Key.ToUpper(), g => g.Select(c => c.CardImageId!).Distinct().ToList());

        var prices = new Dictionary<string, double>();
        int blueprints = 0, noCode = 0, otherSet = 0, noExpKey = 0, altMismatch = 0, notInCatalog = 0;
        var sample = new List<string>();
        var debug = new List<string>();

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

            var byCode = new Dictionary<string, List<(int id, bool alt, double? price)>>();
            foreach (var bp in Arr(bps, "blueprints"))
            {
                blueprints++;
                var name = Str(bp, "name") ?? "";
                var version = Str(bp, "version") ?? "";
                if (debug.Count < 6) debug.Add(bp.GetRawText());
                var m = FindCode(bp, name);
                if (!m.Success) { noCode++; if (sample.Count < 6) sample.Add($"{name} | {version} | {key}"); continue; }
                var prefix = m.Groups[1].Value.ToUpper();
                var code = prefix + "-" + m.Groups[2].Value;
                if (prefix != key) { otherSet++; continue; }
                var bpId = bp.GetProperty("id").GetInt32();
                double? price = products.ValueKind == JsonValueKind.Object && products.TryGetProperty(bpId.ToString(), out var arr) && arr.ValueKind == JsonValueKind.Array ? BestPrice(arr) : null;
                var alt = version != "" || AltRx.IsMatch(name);
                if (!byCode.TryGetValue(code, out var l)) byCode[code] = l = new();
                l.Add((bpId, alt, price));
            }

            foreach (var (code, list) in byCode)
            {
                if (!idsByCode.TryGetValue(code, out var ids)) { notInCatalog++; continue; }
                var baseId = ids.FirstOrDefault(i => i.ToUpper() == code);
                var basePrices = list.Where(x => !x.alt && x.price != null).Select(x => x.price!.Value).ToList();
                if (baseId != null && basePrices.Count > 0) prices[baseId] = basePrices.Min();
                var altIds = ids.Where(i => Regex.IsMatch(i, @"_p\d+$")).OrderBy(Num).ToList();
                var alts = list.Where(x => x.alt).OrderBy(x => x.id).ToList();
                if (alts.Count != altIds.Count) altMismatch++;
                for (var i = 0; i < Math.Min(alts.Count, altIds.Count); i++)
                    if (alts[i].price != null) prices[altIds[i]] = alts[i].price!.Value;
            }
        }

        try { File.WriteAllText(Path.Combine(db.Dir, "cardtrader-debug.json"), "[" + string.Join(",\n", debug) + "]"); } catch { }
        db.SavePrices(new PricesFile { UpdatedAt = DateTime.UtcNow, Currency = "EUR", Prices = prices });
        return new { matched = prices.Count, blueprints, noCode, otherSet, noExpKey, altMismatch, notInCatalog, sample };
    }
}

class CardRow
{
    [JsonPropertyName("card_set_id")] public string? CardSetId { get; set; }
    [JsonPropertyName("card_image_id")] public string? CardImageId { get; set; }
    [JsonPropertyName("card_name")] public string? CardName { get; set; }
    [JsonPropertyName("set_name")] public string? SetName { get; set; }
    [JsonPropertyName("rarity")] public string? Rarity { get; set; }
    [JsonPropertyName("card_color")] public string? CardColor { get; set; }
    [JsonPropertyName("card_type")] public string? CardType { get; set; }
    [JsonPropertyName("card_image")] public string? CardImage { get; set; }
    [JsonPropertyName("card_cost")] public string? CardCost { get; set; }
    [JsonPropertyName("card_power")] public string? CardPower { get; set; }
    [JsonPropertyName("counter_amount")] public string? CounterAmount { get; set; }
    [JsonPropertyName("attribute")] public string? Attribute { get; set; }
    [JsonPropertyName("sub_types")] public string? SubTypes { get; set; }
    [JsonPropertyName("market_price")] public string? MarketPrice { get; set; }

    private static string? S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null
            ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString())
            : null;

    public static CardRow From(JsonElement e) => new()
    {
        CardSetId = S(e, "card_set_id"),
        CardImageId = S(e, "card_image_id"),
        CardName = S(e, "card_name"),
        SetName = S(e, "set_name"),
        Rarity = S(e, "rarity"),
        CardColor = S(e, "card_color"),
        CardType = S(e, "card_type"),
        CardImage = S(e, "card_image"),
        CardCost = S(e, "card_cost"),
        CardPower = S(e, "card_power"),
        CounterAmount = S(e, "counter_amount"),
        Attribute = S(e, "attribute"),
        SubTypes = S(e, "sub_types"),
        MarketPrice = S(e, "market_price"),
    };
}

class DeckRow
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("list")] public string List { get; set; } = "";
}

/// <summary>prezzo di acquisto (per copia) e data in cui la carta è stata aggiunta</summary>
class HoldingRow
{
    public double Buy { get; set; }
    public string Since { get; set; } = "";
    public bool Remove { get; set; }
}

/// <summary>valore della collezione in un giorno</summary>
class SnapshotRow
{
    public string Date { get; set; } = "";
    public double Value { get; set; }
    public double Cost { get; set; }
    public int Copies { get; set; }
    public string Currency { get; set; } = "";
}

using System.Collections.Concurrent;
using System.Text.Json;
using OpTracker.Api.Models;
using OpTracker.Api.Services;

namespace OpTracker.Api.Persistence;

/// <summary>dati condivisi (catalogo, prezzi) + dati per utente</summary>
public class Db
{
    public const string Global = "_global";
    public const string Local = "local";
    private static readonly string[] UserKeys = { "collection.json", "wishlist.json", "holdings.json", "snapshots.json", "decks.json", "openings.json", "alerts.json" };

    private readonly object _lock = new();
    private readonly string _dir;
    private readonly IBlobStore _blob;
    private readonly ConcurrentDictionary<string, Lazy<UserData>> _users = new();
    private readonly ConcurrentDictionary<string, DateTime> _lastUsed = new();
    private Dictionary<string, CardRow> _catalog;
    private PricesFile _prices;
    private Dictionary<string, CardOverride> _overrides;
    private Dictionary<string, List<PricePoint>> _history;
    private List<CalendarEvent> _events;
    private List<BugReport> _reports;
    private Dictionary<string, string> _promoColors;
    public const int MaxPromoColors = 2000;
    /// <summary>colori validi di una carta, come li scrive il catalogo</summary>
    public static readonly string[] CardColors = { "Red", "Green", "Blue", "Purple", "Black", "Yellow" };
    public const int MaxReports = 500;
    private const int MaxPoints = 400;
    public string Dir => _dir;

    /// <summary>documenti condivisi (non di un utente) letti e scritti come testo: la copia dei tornei di Egman</summary>
    public string? LoadShared(string key) => _blob.Load(key, Global);
    public DateTime? SharedUpdated(string key) => _blob.Updated(key, Global);
    public void SaveShared(string key, string json) => _blob.Save(key, json, Global);

    public Db(IWebHostEnvironment env, IConfiguration cfg)
    {
        _dir = Path.Combine(env.ContentRootPath, "data");
        Directory.CreateDirectory(_dir);
        var cs = cfg["Db:ConnectionString"];
        _blob = new FileBlobStore(_dir);
        if (!string.IsNullOrWhiteSpace(cs))
        {
            try { _blob = new PgBlobStore(cs, _dir); Console.WriteLine("[db] connected to PostgreSQL"); }
            catch (Exception e)
            {
                Console.WriteLine($"[db] WARNING: database unreachable ({e.Message}). Using the JSON files in api/data.");
            }
        }
        _catalog = Read<List<CardRow>>(_blob, "catalog.json", Global)?
            .Where(c => c.CardImageId != null)
            .GroupBy(c => c.CardImageId!)
            .ToDictionary(g => g.Key, g => g.First()) ?? new();
        _overrides = Read<Dictionary<string, CardOverride>>(_blob, "catalog-overrides.json", Global) ?? new();
        _prices = Read<PricesFile>(_blob, "prices-cardtrader.json", Global) ?? new();
        _history = Read<Dictionary<string, List<PricePoint>>>(_blob, "price-history.json", Global) ?? new();
        _events = Read<List<CalendarEvent>>(_blob, "calendar-events.json", Global) ?? new();
        _reports = Read<List<BugReport>>(_blob, "bug-reports.json", Global) ?? new();
        _promoColors = Read<Dictionary<string, string>>(_blob, "promo-colors.json", Global) ?? new();
    }

    public static T? Read<T>(IBlobStore blob, string file, string user)
    {
        var json = blob.Load(file, user);
        return json is null ? default : JsonSerializer.Deserialize<T>(json);
    }

    /// <summary>
    /// dati dell'utente. Il proprietario parte dai dati locali già esistenti: per ogni file che non ha ancora, copia quello locale.
    /// Lazy garantisce che con richieste parallele l'operazione avvenga una volta sola.
    /// </summary>
    public UserData User(string uid, bool seedFromLocal)
    {
        _lastUsed[uid] = DateTime.UtcNow;
        return _users.GetOrAdd(uid, id => new Lazy<UserData>(() =>
        {
            if (seedFromLocal && id != Local)
                foreach (var k in UserKeys)
                    if (_blob.Load(k, id) == null && _blob.Load(k, Local) is { } v) _blob.Save(k, v, id);
            return new UserData(_blob, id);
        }, LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    /// <summary>utenti attualmente tenuti in memoria</summary>
    public int CachedUsers => _users.Count;

    /// <summary>
    /// toglie dalla memoria gli utenti fermi da più di <paramref name="idle"/>. I dati restano nel database (ogni modifica è già salvata);
    /// alla richiesta successiva vengono riletti. Restituisce quanti ne ha tolti.
    /// </summary>
    public int EvictIdle(TimeSpan idle, DateTime now)
    {
        var n = 0;
        foreach (var (uid, last) in _lastUsed.ToArray())
        {
            if (uid == Local || now - last < idle) continue;
            if (_users.TryRemove(uid, out _)) { _lastUsed.TryRemove(uid, out _); n++; }
        }
        return n;
    }

    /// <summary>elimina collezione, wishlist, acquisti, snapshot e mazzi di un utente</summary>
    public void DeleteUser(string uid)
    {
        if (uid is Local or Global) throw new ArgumentException("Shared data cannot be deleted.", nameof(uid));
        _users.TryRemove(uid, out _);
        _lastUsed.TryRemove(uid, out _);
        _blob.DeleteUser(uid);
    }

    // ---- catalogo (condiviso) ----
    /// <summary>il catalogo; alle carte senza colore si applica la tabella dei colori impostata a mano (codice → colore)</summary>
    public List<CardRow> Catalog() { lock (_lock) return _catalog.Values.Select(WithPromoColor).ToList(); }

    private CardRow WithPromoColor(CardRow c)
    {
        if (c.CardSetId == null || HasColor(c.CardColor) || !_promoColors.TryGetValue(c.CardSetId.ToUpperInvariant(), out var color)) return c;
        var copy = CardFields.Clone(c);
        copy.CardColor = color;
        return copy;
    }

    /// <summary>true se il testo contiene almeno un colore valido</summary>
    public static bool HasColor(string? s) =>
        !string.IsNullOrWhiteSpace(s) && s.Split(new[] { ' ', '/', ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Any(w => CardColors.Contains(w, StringComparer.OrdinalIgnoreCase));

    /// <summary>colori impostati a mano e codici che nel catalogo non hanno colore in nessuna versione</summary>
    public PromoColorsView PromoColors()
    {
        lock (_lock)
        {
            var groups = _catalog.Values.Where(c => c.CardSetId != null).GroupBy(c => c.CardSetId!.ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.ToList());
            string? NameOf(string code) => groups.TryGetValue(code, out var l) ? l.Select(c => c.CardName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) : null;
            var entries = _promoColors.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => new PromoColorEntry(kv.Key, kv.Value, NameOf(kv.Key))).ToList();
            var missing = groups.Where(g => !_promoColors.ContainsKey(g.Key) && !g.Value.Any(c => HasColor(c.CardColor)))
                .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new PromoColorEntry(g.Key, "", NameOf(g.Key))).ToList();
            return new PromoColorsView(entries, missing);
        }
    }

    /// <summary>imposta il colore di un codice; false se la tabella è piena</summary>
    public bool SetPromoColor(string code, string color)
    {
        lock (_lock)
        {
            code = code.ToUpperInvariant();
            if (!_promoColors.ContainsKey(code) && _promoColors.Count >= MaxPromoColors) return false;
            _promoColors[code] = color;
            _blob.Save("promo-colors.json", JsonSerializer.Serialize(_promoColors), Global);
            return true;
        }
    }

    public void RemovePromoColor(string code)
    {
        lock (_lock)
            if (_promoColors.Remove(code.ToUpperInvariant()))
                _blob.Save("promo-colors.json", JsonSerializer.Serialize(_promoColors), Global);
    }

    public object Meta()
    {
        lock (_lock)
            return new { count = _catalog.Count, updatedAt = _blob.Updated("catalog.json", Global), storage = _blob.Kind };
    }

    public int Merge(IEnumerable<CardRow> items)
    {
        lock (_lock)
        {
            foreach (var c in items)
            {
                if (string.IsNullOrEmpty(c.CardImageId) || string.IsNullOrEmpty(c.CardSetId)) continue;
                var row = c;
                if (_overrides.TryGetValue(c.CardImageId, out var ov) && _catalog.TryGetValue(c.CardImageId, out var mine))
                    row = ApplyOverride(c, mine, ov);
                _catalog[c.CardImageId] = row;
            }
            Persist();
            return _catalog.Count;
        }
    }

    /// <summary>
    /// una carta toccata a mano riceve i dati delle API: i campi non modificati si aggiornano, quelli modificati restano miei;
    /// se le API li hanno cambiati rispetto a quanto avevo visto, nasce un conflitto da risolvere
    /// </summary>
    private CardRow ApplyOverride(CardRow api, CardRow mine, CardOverride ov)
    {
        ov.Custom = false; // ora le API conoscono la carta
        foreach (var f in ov.Edits.Keys.ToList())
        {
            var a = CardFields.Norm(CardFields.Get(api, f));
            var m = CardFields.Norm(CardFields.Get(mine, f));
            if (a == m)
            {
                ov.Edits.Remove(f);
                ov.Conflicts.Remove(f);
                continue;
            }
            CardFields.Set(api, f, CardFields.Get(mine, f));
            if (a != CardFields.Norm(ov.Edits[f])) ov.Conflicts[f] = a;
            else ov.Conflicts.Remove(f);
        }
        Tidy(api.CardImageId!, ov);
        return api;
    }

    private void Tidy(string id, CardOverride ov)
    {
        if (!ov.Custom && ov.Edits.Count == 0 && ov.Conflicts.Count == 0) _overrides.Remove(id);
        else _overrides[id] = ov;
    }

    private void Persist()
    {
        _blob.Save("catalog.json", JsonSerializer.Serialize(_catalog.Values.ToList()), Global);
        _blob.Save("catalog-overrides.json", JsonSerializer.Serialize(_overrides), Global);
    }

    /// <summary>carta creata a mano; false se l'identificativo esiste già</summary>
    public bool CreateCard(CardRow c)
    {
        lock (_lock)
        {
            if (string.IsNullOrEmpty(c.CardImageId) || _catalog.ContainsKey(c.CardImageId)) return false;
            var card = CardFields.Clone(c);
            card.MarketPrice = null;
            foreach (var f in CardFields.Editable)
            {
                var v = CardFields.Norm(CardFields.Get(card, f));
                CardFields.Set(card, f, v);
            }
            var ov = new CardOverride { Custom = true };
            foreach (var f in CardFields.Editable)
                if (CardFields.Get(card, f) != null) ov.Edits[f] = null;
            _catalog[card.CardImageId!] = card;
            _overrides[card.CardImageId!] = ov;
            Persist();
            return true;
        }
    }

    /// <summary>modifica a mano alcuni campi; i campi che cambiano diventano "miei" e restano tali finché non li allineo alle API</summary>
    public bool EditCard(string id, IDictionary<string, string?> values)
    {
        lock (_lock)
        {
            if (!_catalog.TryGetValue(id, out var current)) return false;
            var card = CardFields.Clone(current);
            var ov = _overrides.GetValueOrDefault(id) ?? new CardOverride();
            foreach (var (f, raw) in values)
            {
                if (!CardFields.Editable.Contains(f)) continue;
                var v = CardFields.Norm(raw);
                var cur = CardFields.Norm(CardFields.Get(card, f));
                if (v == cur) continue;
                if (!ov.Edits.ContainsKey(f)) ov.Edits[f] = cur; // il valore di prima è quello delle API
                CardFields.Set(card, f, v);
                if (v == CardFields.Norm(ov.Edits[f]) && !ov.Conflicts.ContainsKey(f)) ov.Edits.Remove(f); // tornato come le API
            }
            _catalog[id] = card;
            Tidy(id, ov);
            Persist();
            return true;
        }
    }

    /// <summary>risolve un campo: "api" lo allinea alle API, "mine" tiene il mio (con un valore corretto, se dato)</summary>
    public bool ResolveCard(string id, string field, string action, string? value)
    {
        lock (_lock)
        {
            if (!_catalog.TryGetValue(id, out var current) || !_overrides.TryGetValue(id, out var ov) || !ov.Edits.ContainsKey(field)) return false;
            var card = CardFields.Clone(current);
            var api = CardFields.Norm(ov.Conflicts.TryGetValue(field, out var cv) ? cv : ov.Edits[field]);
            if (action == "api")
            {
                CardFields.Set(card, field, api);
                ov.Edits.Remove(field);
            }
            else
            {
                var v = value != null ? CardFields.Norm(value) : CardFields.Norm(CardFields.Get(card, field));
                CardFields.Set(card, field, v);
                if (v == api) ov.Edits.Remove(field);
                else ov.Edits[field] = api; // d'ora in poi il confronto parte da questo valore delle API
            }
            ov.Conflicts.Remove(field);
            _catalog[id] = card;
            Tidy(id, ov);
            Persist();
            return true;
        }
    }

    /// <summary>elimina una carta creata a mano (quelle delle API non si eliminano)</summary>
    public bool DeleteCard(string id)
    {
        lock (_lock)
        {
            if (!_overrides.TryGetValue(id, out var ov) || !ov.Custom) return false;
            _catalog.Remove(id);
            _overrides.Remove(id);
            Persist();
            return true;
        }
    }

    /// <summary>carte create o modificate a mano, con i campi toccati</summary>
    public List<OverrideCard> Overrides()
    {
        lock (_lock)
        {
            var list = new List<OverrideCard>();
            foreach (var (id, ov) in _overrides)
            {
                if (!_catalog.TryGetValue(id, out var card)) continue;
                var fields = ov.Edits
                    .Select(e => new OverrideField(e.Key, CardFields.Get(card, e.Key),
                        ov.Conflicts.TryGetValue(e.Key, out var c) ? c : e.Value, ov.Conflicts.ContainsKey(e.Key)))
                    .OrderByDescending(x => x.Conflict).ThenBy(x => x.Field).ToList();
                list.Add(new OverrideCard(id, card.CardSetId, card.CardName, card.SetName, ov.Custom, fields));
            }
            return list.OrderByDescending(x => x.Fields.Any(f => f.Conflict)).ThenBy(x => x.ImageId, StringComparer.Ordinal).ToList();
        }
    }

    // ---- prezzi (condivisi) ----
    public PricesFile Prices() { lock (_lock) return _prices; }

    public void SavePrices(PricesFile p)
    {
        lock (_lock)
        {
            _prices = p;
            _blob.Save("prices-cardtrader.json", JsonSerializer.Serialize(p), Global);
            RecordHistory(p.Prices, (p.UpdatedAt ?? DateTime.UtcNow).ToString("yyyy-MM-dd"));
        }
    }

    /// <summary>storico dei prezzi: si aggiunge un punto solo quando il prezzo cambia (o per il primo giorno); lo stesso giorno sostituisce il punto</summary>
    private void RecordHistory(Dictionary<string, double> prices, string day)
    {
        foreach (var (id, price) in prices)
        {
            if (price <= 0) continue;
            if (!_history.TryGetValue(id, out var list)) _history[id] = list = new();
            if (list.Count > 0 && list[^1].D == day) list[^1] = new PricePoint(day, price);
            else if (list.Count == 0 || Math.Abs(list[^1].P - price) > 0.0001) list.Add(new PricePoint(day, price));
            if (list.Count > MaxPoints) list.RemoveRange(0, list.Count - MaxPoints);
        }
        _blob.Save("price-history.json", JsonSerializer.Serialize(_history), Global);
    }

    /// <summary>prezzo di riferimento di ogni versione di N giorni fa (l'ultimo punto fino a quel giorno, o il primo se lo storico è più recente); solo le versioni il cui prezzo è cambiato da allora</summary>
    public Dictionary<string, double> PriceChanges(int days, DateTime? now = null)
    {
        var cutoff = (now ?? DateTime.UtcNow).AddDays(-Math.Clamp(days, 1, 365)).ToString("yyyy-MM-dd");
        var res = new Dictionary<string, double>();
        lock (_lock)
            foreach (var (id, list) in _history)
            {
                if (list.Count == 0) continue;
                var past = list.LastOrDefault(x => string.CompareOrdinal(x.D, cutoff) <= 0) ?? list[0];
                if (Math.Abs(past.P - list[^1].P) > 0.0001) res[id] = past.P;
            }
        return res;
    }

    /// <summary>storico dei prezzi di tutte le versioni di una carta (per codice)</summary>
    public object PriceHistory(string code)
    {
        lock (_lock)
        {
            var versions = _catalog.Values
                .Where(c => string.Equals(c.CardSetId, code, StringComparison.OrdinalIgnoreCase) && c.CardImageId != null)
                .Select(c => c.CardImageId!)
                .OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => new { imageId = id, points = _history.TryGetValue(id, out var l) ? l.ToList() : new List<PricePoint>() })
                .ToList();
            return new { currency = _prices.Currency, versions };
        }
    }

    // ---- calendario (eventi inseriti a mano dall'amministratore, mai toccati dagli aggiornamenti automatici) ----
    public List<CalendarEvent> Events() { lock (_lock) return _events.OrderBy(e => e.Date, StringComparer.Ordinal).ThenBy(e => e.Title, StringComparer.Ordinal).ToList(); }

    /// <summary>crea (id vuoto) o modifica un evento; false se l'id non esiste</summary>
    public bool SaveEvent(CalendarEvent e, out string id)
    {
        lock (_lock)
        {
            e.Title = e.Title.Trim();
            e.Url = e.Url.Trim();
            if (e.Id == "")
            {
                e.Id = Guid.NewGuid().ToString("N")[..12];
                _events.Add(e);
            }
            else
            {
                var i = _events.FindIndex(x => x.Id == e.Id);
                if (i < 0) { id = e.Id; return false; }
                _events[i] = e;
            }
            id = e.Id;
            _blob.Save("calendar-events.json", JsonSerializer.Serialize(_events), Global);
            return true;
        }
    }

    /// <summary>aggiunge gli eventi che non ci sono già (stessa data e stesso titolo); restituisce quanti ne ha aggiunti</summary>
    public int ImportEvents(IEnumerable<CalendarEvent> items)
    {
        lock (_lock)
        {
            var added = 0;
            var changed = false;
            foreach (var e in items)
            {
                var same = _events.FirstOrDefault(x => x.Date == e.Date && x.Title == e.Title);
                if (same != null)
                {
                    // un evento già importato col link generico passa alla pagina del prodotto
                    if (same.Url == ReleaseCalendar.Site && e.Url != same.Url) { same.Url = e.Url; changed = true; }
                    continue;
                }
                _events.Add(new CalendarEvent { Id = Guid.NewGuid().ToString("N")[..12], Date = e.Date, Title = e.Title, Kind = e.Kind, Url = e.Url });
                added++;
            }
            if (added > 0 || changed) _blob.Save("calendar-events.json", JsonSerializer.Serialize(_events), Global);
            return added;
        }
    }

    public bool DeleteEvent(string id)
    {
        lock (_lock)
        {
            if (_events.RemoveAll(e => e.Id == id) == 0) return false;
            _blob.Save("calendar-events.json", JsonSerializer.Serialize(_events), Global);
            return true;
        }
    }

    // ---- segnalazioni degli utenti (si tengono le ultime MaxReports) ----
    public List<BugReport> Reports() { lock (_lock) return _reports.OrderByDescending(r => r.At, StringComparer.Ordinal).ToList(); }

    public void AddReport(BugReport r)
    {
        lock (_lock)
        {
            r.Id = Guid.NewGuid().ToString("N")[..12];
            r.At = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            r.Message = r.Message.Trim();
            _reports.Add(r);
            if (_reports.Count > MaxReports) _reports.RemoveRange(0, _reports.Count - MaxReports);
            _blob.Save("bug-reports.json", JsonSerializer.Serialize(_reports), Global);
        }
    }

    public bool DeleteReport(string id)
    {
        lock (_lock)
        {
            if (_reports.RemoveAll(r => r.Id == id) == 0) return false;
            _blob.Save("bug-reports.json", JsonSerializer.Serialize(_reports), Global);
            return true;
        }
    }
}

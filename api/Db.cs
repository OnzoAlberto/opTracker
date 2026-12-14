using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>dati condivisi (catalogo, prezzi) + dati per utente</summary>
class Db
{
    public const string Global = "_global";
    public const string Local = "local";
    private static readonly string[] UserKeys = { "collection.json", "wishlist.json", "holdings.json", "snapshots.json", "decks.json" };

    private readonly object _lock = new();
    private readonly string _dir;
    private readonly IBlobStore _blob;
    private readonly ConcurrentDictionary<string, Lazy<UserData>> _users = new();
    private Dictionary<string, CardRow> _catalog;
    private PricesFile _prices;
    public string Dir => _dir;

    public Db(IWebHostEnvironment env, IConfiguration cfg)
    {
        _dir = Path.Combine(env.ContentRootPath, "data");
        Directory.CreateDirectory(_dir);
        var cs = cfg["Db:ConnectionString"];
        _blob = new FileBlobStore(_dir);
        if (!string.IsNullOrWhiteSpace(cs))
        {
            try { _blob = new PgBlobStore(cs, _dir); Console.WriteLine("[db] connesso a PostgreSQL"); }
            catch (Exception e)
            {
                Console.WriteLine($"[db] ATTENZIONE: database non raggiungibile ({e.Message}). Uso i file JSON in api/data.");
            }
        }
        _catalog = Read<List<CardRow>>(_blob, "catalog.json", Global)?
            .Where(c => c.CardImageId != null)
            .GroupBy(c => c.CardImageId!)
            .ToDictionary(g => g.Key, g => g.First()) ?? new();
        _prices = Read<PricesFile>(_blob, "prices-cardtrader.json", Global) ?? new();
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
        return _users.GetOrAdd(uid, id => new Lazy<UserData>(() =>
        {
            if (seedFromLocal && id != Local)
                foreach (var k in UserKeys)
                    if (_blob.Load(k, id) == null && _blob.Load(k, Local) is { } v) _blob.Save(k, v, id);
            return new UserData(_blob, id);
        }, LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    // ---- catalogo (condiviso) ----
    public List<CardRow> Catalog() { lock (_lock) return _catalog.Values.ToList(); }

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
                if (!string.IsNullOrEmpty(c.CardImageId) && !string.IsNullOrEmpty(c.CardSetId))
                    _catalog[c.CardImageId] = c;
            _blob.Save("catalog.json", JsonSerializer.Serialize(_catalog.Values.ToList()), Global);
            return _catalog.Count;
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
        }
    }
}

/// <summary>collezione, wishlist, acquisti, snapshot e mazzi di un singolo utente</summary>
class UserData
{
    private readonly object _lock = new();
    private readonly IBlobStore _blob;
    private readonly string _uid;
    private Dictionary<string, int> _collection;
    private Dictionary<string, int> _wishlist;
    private Dictionary<string, HoldingRow> _holdings;
    private List<SnapshotRow> _snapshots;
    private List<DeckRow> _decks;

    public UserData(IBlobStore blob, string uid)
    {
        _blob = blob;
        _uid = uid;
        _collection = Db.Read<Dictionary<string, int>>(blob, "collection.json", uid) ?? new();
        _wishlist = Db.Read<Dictionary<string, int>>(blob, "wishlist.json", uid) ?? new();
        _holdings = Db.Read<Dictionary<string, HoldingRow>>(blob, "holdings.json", uid) ?? new();
        _snapshots = Db.Read<List<SnapshotRow>>(blob, "snapshots.json", uid) ?? new();
        _decks = Db.Read<List<DeckRow>>(blob, "decks.json", uid) ?? new();
    }

    private void Save(string file, object data) => _blob.Save(file, JsonSerializer.Serialize(data), _uid);

    public Dictionary<string, int> Collection() { lock (_lock) return new(_collection); }

    public void SetQty(string imageId, int qty)
    {
        lock (_lock)
        {
            if (qty <= 0) _collection.Remove(imageId); else _collection[imageId] = qty;
            Save("collection.json", _collection);
        }
    }

    public void ReplaceCollection(Dictionary<string, int> data)
    {
        lock (_lock)
        {
            _collection = data.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
            Save("collection.json", _collection);
        }
    }

    public Dictionary<string, HoldingRow> Holdings() { lock (_lock) return new(_holdings); }

    public void SetHolding(string imageId, HoldingRow h)
    {
        lock (_lock)
        {
            if (h.Remove) _holdings.Remove(imageId); else _holdings[imageId] = h;
            Save("holdings.json", _holdings);
        }
    }

    /// <summary>aggiunge solo le voci mancanti, senza toccare quelle esistenti</summary>
    public void AddHoldings(Dictionary<string, HoldingRow> data)
    {
        lock (_lock)
        {
            foreach (var kv in data) _holdings.TryAdd(kv.Key, kv.Value);
            Save("holdings.json", _holdings);
        }
    }

    public List<SnapshotRow> Snapshots() { lock (_lock) return _snapshots.OrderBy(s => s.Date).ToList(); }

    public void UpsertSnapshot(SnapshotRow s)
    {
        lock (_lock)
        {
            _snapshots.RemoveAll(x => x.Date == s.Date);
            _snapshots.Add(s);
            Save("snapshots.json", _snapshots.OrderBy(x => x.Date).ToList());
        }
    }

    public Dictionary<string, int> Wishlist() { lock (_lock) return new(_wishlist); }

    public void SetWanted(string imageId, int qty)
    {
        lock (_lock)
        {
            if (qty <= 0) _wishlist.Remove(imageId); else _wishlist[imageId] = qty;
            Save("wishlist.json", _wishlist);
        }
    }

    public List<DeckRow> Decks() { lock (_lock) return _decks.ToList(); }

    public void UpsertDeck(DeckRow d)
    {
        lock (_lock)
        {
            var i = _decks.FindIndex(x => x.Id == d.Id);
            if (i >= 0) _decks[i] = d; else _decks.Add(d);
            Save("decks.json", _decks);
        }
    }

    public void DeleteDeck(string id)
    {
        lock (_lock)
        {
            _decks.RemoveAll(x => x.Id == id);
            Save("decks.json", _decks);
        }
    }
}

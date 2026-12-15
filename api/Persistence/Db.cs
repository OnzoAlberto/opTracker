using System.Collections.Concurrent;
using System.Text.Json;
using OpTracker.Api.Models;

namespace OpTracker.Api.Persistence;

/// <summary>dati condivisi (catalogo, prezzi) + dati per utente</summary>
public class Db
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

    /// <summary>elimina collezione, wishlist, acquisti, snapshot e mazzi di un utente</summary>
    public void DeleteUser(string uid)
    {
        if (uid is Local or Global) throw new ArgumentException("Shared data cannot be deleted.", nameof(uid));
        _users.TryRemove(uid, out _);
        _blob.DeleteUser(uid);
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

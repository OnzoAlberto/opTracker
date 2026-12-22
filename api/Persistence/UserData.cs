using System.Collections.Concurrent;
using System.Text.Json;
using OpTracker.Api.Models;

namespace OpTracker.Api.Persistence;

/// <summary>collezione, wishlist, acquisti, snapshot, mazzi e aperture di un singolo utente</summary>
public class UserData
{
    /// <summary>limiti per utente: carte diverse in collezione, wishlist e acquisti; giorni di storico del valore</summary>
    public const int MaxEntries = 100_000;
    public const int MaxSnapshots = 5_000;

    private readonly object _lock = new();
    private readonly IBlobStore _blob;
    private readonly string _uid;
    private Dictionary<string, int> _collection;
    private Dictionary<string, int> _wishlist;
    private Dictionary<string, HoldingRow> _holdings;
    private List<SnapshotRow> _snapshots;
    private List<DeckRow> _decks;
    private List<OpeningRow> _openings;
    private Dictionary<string, double> _alerts;

    public UserData(IBlobStore blob, string uid)
    {
        _blob = blob;
        _uid = uid;
        _collection = Db.Read<Dictionary<string, int>>(blob, "collection.json", uid) ?? new();
        _wishlist = Db.Read<Dictionary<string, int>>(blob, "wishlist.json", uid) ?? new();
        _holdings = Db.Read<Dictionary<string, HoldingRow>>(blob, "holdings.json", uid) ?? new();
        _snapshots = Db.Read<List<SnapshotRow>>(blob, "snapshots.json", uid) ?? new();
        _decks = Db.Read<List<DeckRow>>(blob, "decks.json", uid) ?? new();
        _openings = Db.Read<List<OpeningRow>>(blob, "openings.json", uid) ?? new();
        _alerts = Db.Read<Dictionary<string, double>>(blob, "alerts.json", uid) ?? new();
    }

    private void Save(string file, object data) => _blob.Save(file, JsonSerializer.Serialize(data), _uid);

    public Dictionary<string, int> Collection() { lock (_lock) return new(_collection); }

    /// <summary>false se la collezione ha già il massimo di carte diverse e questa sarebbe nuova</summary>
    public bool SetQty(string imageId, int qty)
    {
        lock (_lock)
        {
            if (qty > 0 && _collection.Count >= MaxEntries && !_collection.ContainsKey(imageId)) return false;
            if (qty <= 0) _collection.Remove(imageId); else _collection[imageId] = qty;
            Save("collection.json", _collection);
            return true;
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

    public bool SetHolding(string imageId, HoldingRow h)
    {
        lock (_lock)
        {
            if (!h.Remove && _holdings.Count >= MaxEntries && !_holdings.ContainsKey(imageId)) return false;
            if (h.Remove) _holdings.Remove(imageId); else _holdings[imageId] = h;
            Save("holdings.json", _holdings);
            return true;
        }
    }

    /// <summary>aggiunge solo le voci mancanti, senza toccare quelle esistenti</summary>
    public void AddHoldings(Dictionary<string, HoldingRow> data)
    {
        lock (_lock)
        {
            foreach (var kv in data) if (_holdings.Count < MaxEntries) _holdings.TryAdd(kv.Key, kv.Value);
            Save("holdings.json", _holdings);
        }
    }

    public List<SnapshotRow> Snapshots() { lock (_lock) return _snapshots.OrderBy(s => s.Date).ToList(); }

    public bool UpsertSnapshot(SnapshotRow s)
    {
        lock (_lock)
        {
            if (_snapshots.Count >= MaxSnapshots && !_snapshots.Any(x => x.Date == s.Date)) return false;
            _snapshots.RemoveAll(x => x.Date == s.Date);
            _snapshots.Add(s);
            Save("snapshots.json", _snapshots.OrderBy(x => x.Date).ToList());
            return true;
        }
    }

    public Dictionary<string, int> Wishlist() { lock (_lock) return new(_wishlist); }

    public bool SetWanted(string imageId, int qty)
    {
        lock (_lock)
        {
            if (qty > 0 && _wishlist.Count >= MaxEntries && !_wishlist.ContainsKey(imageId)) return false;
            if (qty <= 0) _wishlist.Remove(imageId); else _wishlist[imageId] = qty;
            Save("wishlist.json", _wishlist);
            return true;
        }
    }

    /// <summary>soglie di prezzo per l'avviso in wishlist (imageId → prezzo)</summary>
    public Dictionary<string, double> Alerts() { lock (_lock) return new(_alerts); }

    /// <summary>imposta la soglia di una carta (0 o meno la toglie); false se il limite è raggiunto</summary>
    public bool SetAlert(string imageId, double price)
    {
        lock (_lock)
        {
            if (price > 0 && _alerts.Count >= MaxEntries && !_alerts.ContainsKey(imageId)) return false;
            if (price <= 0) _alerts.Remove(imageId); else _alerts[imageId] = Math.Round(price, 2);
            Save("alerts.json", _alerts);
            return true;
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

    public List<OpeningRow> Openings() { lock (_lock) return _openings.OrderByDescending(o => o.Date, StringComparer.Ordinal).ToList(); }

    public void UpsertOpening(OpeningRow o)
    {
        lock (_lock)
        {
            var i = _openings.FindIndex(x => x.Id == o.Id);
            if (i >= 0) _openings[i] = o; else _openings.Add(o);
            Save("openings.json", _openings);
        }
    }

    public void DeleteOpening(string id)
    {
        lock (_lock)
        {
            _openings.RemoveAll(x => x.Id == id);
            Save("openings.json", _openings);
        }
    }
}

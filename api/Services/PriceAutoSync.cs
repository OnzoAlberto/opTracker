namespace OpTracker.Api.Services;

/// <summary>
/// Aggiorna da solo i prezzi CardTrader una volta al giorno (se il token c'è), così lo storico dei prezzi si riempie senza interventi.
/// Si disattiva con Prices:AutoSync=false.
/// </summary>
public class PriceAutoSync : BackgroundService
{
    private readonly Persistence.Db _db;
    private readonly CardTraderService _ct;
    private readonly IConfiguration _cfg;

    public PriceAutoSync(Persistence.Db db, CardTraderService ct, IConfiguration cfg) { _db = db; _ct = ct; _cfg = cfg; }

    /// <summary>serve aggiornare se i prezzi hanno più di 23 ore (o non ci sono)</summary>
    public static bool IsDue(DateTime? updatedAt, DateTime now) => updatedAt == null || now - updatedAt.Value > TimeSpan.FromHours(23);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (_cfg.GetValue("Prices:AutoSync", true) == false) return;
        try { await Task.Delay(TimeSpan.FromMinutes(2), stop); } catch (OperationCanceledException) { return; }
        while (!stop.IsCancellationRequested)
        {
            var wait = TimeSpan.FromMinutes(30);
            if (_ct.HasToken && IsDue(_db.Prices().UpdatedAt, DateTime.UtcNow))
            {
                try { await _ct.SyncAsync(); }
                catch (Exception ex) { Console.WriteLine($"[prices] automatic update failed: {ex.Message}"); wait = TimeSpan.FromHours(3); }
            }
            try { await Task.Delay(wait, stop); } catch (OperationCanceledException) { return; }
        }
    }
}

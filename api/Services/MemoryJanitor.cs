namespace OpTracker.Api.Services;

/// <summary>
/// Tiene bassa la memoria: ogni 30 minuti toglie dalla cache gli utenti inattivi (Cache:IdleHours, default 6; 0 = mai).
/// I dati restano nel database. Opzionale: Restart:DailyAtUtc="HH:mm" riavvia il processo una volta al giorno (Render lo rilancia da solo).
/// </summary>
public class MemoryJanitor : BackgroundService
{
    private readonly Persistence.Db _db;
    private readonly IConfiguration _cfg;
    private readonly IHostApplicationLifetime _life;

    public MemoryJanitor(Persistence.Db db, IConfiguration cfg, IHostApplicationLifetime life) { _db = db; _cfg = cfg; _life = life; }

    /// <summary>prossimo riavvio a partire da <paramref name="now"/> (UTC) per l'orario "HH:mm"; null se non valido</summary>
    public static DateTime? NextRestart(string? hhmm, DateTime now)
    {
        if (!TimeOnly.TryParseExact(hhmm?.Trim(), "HH:mm", null, System.Globalization.DateTimeStyles.None, out var t)) return null;
        var at = now.Date + t.ToTimeSpan();
        return at > now ? at : at.AddDays(1);
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var hours = _cfg.GetValue("Cache:IdleHours", 6.0);
        var restartAt = NextRestart(_cfg["Restart:DailyAtUtc"], DateTime.UtcNow);
        while (!stop.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromMinutes(30), stop); } catch (OperationCanceledException) { return; }
            if (hours > 0)
            {
                var n = _db.EvictIdle(TimeSpan.FromHours(hours), DateTime.UtcNow);
                if (n > 0) Console.WriteLine($"[cache] unloaded {n} idle users, {_db.CachedUsers} left in memory");
            }
            if (restartAt is { } r && DateTime.UtcNow >= r)
            {
                Console.WriteLine("[restart] scheduled daily restart");
                _life.StopApplication();
                return;
            }
        }
    }
}

namespace OpTracker.Api.Services;

/// <summary>all'avvio del server (deploy o riavvio notturno) scarica una volta i dati dei tornei di Egman: gli utenti trovano già la copia aggiornata</summary>
public class TopWarmup : BackgroundService
{
    private readonly TopService _top;
    private readonly TimeSpan _delay;

    public TopWarmup(TopService top, IConfiguration cfg)
    {
        _top = top;
        _delay = TimeSpan.FromSeconds(int.TryParse(cfg["Warmup:DelaySeconds"], out var s) && s >= 0 ? s : 20);
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            await Task.Delay(_delay, stop);
            var ok = await _top.WarmAsync();
            Console.WriteLine(ok ? "[top] tournament data refreshed at startup" : "[top] tournament data unavailable at startup (using saved copy, if any)");
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Console.WriteLine($"[top] startup refresh failed: {e.Message}"); }
    }
}

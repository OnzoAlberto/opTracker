namespace OpTracker.Api.Models;

/// <summary>prezzo di acquisto (per copia) e data in cui la carta è stata aggiunta</summary>
public class HoldingRow
{
    public double Buy { get; set; }
    public string Since { get; set; } = "";
    public bool Remove { get; set; }
}

namespace OpTracker.Api.Models;

/// <summary>valore della collezione in un giorno</summary>
public class SnapshotRow
{
    public string Date { get; set; } = "";
    public double Value { get; set; }
    public double Cost { get; set; }
    public int Copies { get; set; }
    public string Currency { get; set; } = "";
}

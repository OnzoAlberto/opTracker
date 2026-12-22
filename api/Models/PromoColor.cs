namespace OpTracker.Api.Models;

public record PromoColorEntry(string Code, string Color, string? Name);

/// <summary>per la dashboard admin: colori già impostati e codici ancora senza colore</summary>
public record PromoColorsView(List<PromoColorEntry> Entries, List<PromoColorEntry> Missing);

public class PromoColorInput
{
    public string Color { get; set; } = "";
}

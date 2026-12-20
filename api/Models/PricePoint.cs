using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

/// <summary>prezzo di una versione in un giorno (d = yyyy-MM-dd)</summary>
public record PricePoint([property: JsonPropertyName("d")] string D, [property: JsonPropertyName("p")] double P);

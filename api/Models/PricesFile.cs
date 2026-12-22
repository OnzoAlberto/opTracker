using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

/// <summary>prezzi per carta (imageId → prezzo), condivisi tra gli utenti</summary>
public class PricesFile
{
    [JsonPropertyName("updatedAt")] public DateTime? UpdatedAt { get; set; }
    [JsonPropertyName("currency")] public string Currency { get; set; } = "EUR";
    [JsonPropertyName("prices")] public Dictionary<string, double> Prices { get; set; } = new();
    /// <summary>pagina CardTrader di ogni carta (imageId → blueprint), per i link di acquisto</summary>
    [JsonPropertyName("blueprints")] public Dictionary<string, int> Blueprints { get; set; } = new();
}

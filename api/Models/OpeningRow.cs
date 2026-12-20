using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

/// <summary>apertura di buste registrata dall'utente: data, set, numero di buste, spesa e nota facoltative</summary>
public class OpeningRow
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("date")] public string Date { get; set; } = "";
    [JsonPropertyName("set")] public string Set { get; set; } = "";
    [JsonPropertyName("packs")] public int Packs { get; set; }
    [JsonPropertyName("spent")] public double Spent { get; set; }
    [JsonPropertyName("note")] public string Note { get; set; } = "";
}

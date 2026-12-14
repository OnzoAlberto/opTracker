using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

/// <summary>mazzo salvato: lista in formato NxCODICE</summary>
public class DeckRow
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("list")] public string List { get; set; } = "";
}

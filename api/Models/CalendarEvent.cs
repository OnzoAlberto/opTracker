using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

/// <summary>evento del calendario inserito a mano dall'amministratore (uscita di un set, torneo, altro)</summary>
public class CalendarEvent
{
    public static readonly string[] Kinds = { "set", "tournament", "other" };

    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>yyyy-MM-dd</summary>
    [JsonPropertyName("date")] public string Date { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "other";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
}

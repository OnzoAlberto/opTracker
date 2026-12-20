using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

/// <summary>segnalazione di un problema o di un'idea inviata dagli utenti (anche senza account)</summary>
public class BugReport
{
    public static readonly string[] Kinds = { "bug", "idea" };

    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>istante dell'invio (UTC, ISO 8601)</summary>
    [JsonPropertyName("at")] public string At { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "bug";
    [JsonPropertyName("message")] public string Message { get; set; } = "";
    /// <summary>facoltativo: indirizzo a cui rispondere, scritto a mano dall'utente</summary>
    [JsonPropertyName("contact")] public string Contact { get; set; } = "";
    [JsonPropertyName("page")] public string Page { get; set; } = "";
    [JsonPropertyName("lang")] public string Lang { get; set; } = "";
    [JsonPropertyName("browser")] public string Browser { get; set; } = "";
}

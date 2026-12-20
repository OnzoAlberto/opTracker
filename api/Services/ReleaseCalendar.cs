using OpTracker.Api.Models;

namespace OpTracker.Api.Services;

/// <summary>uscite ufficiali note (sito Bandai e rivenditori, edizione inglese), importabili nel calendario dall'amministratore</summary>
public static class ReleaseCalendar
{
    /// <summary>pagina generale dei prodotti, usata solo se il prodotto non ha ancora una pagina sua</summary>
    public const string Site = "https://en.onepiece-cardgame.com/products/";
    
    public static readonly IReadOnlyList<CalendarEvent> Official = new[]
    {
        Set("2026-12-18", "ST-37 Starter Deck - The Desert Princess and the Pirates", "st37"),
        Set("2026-12-18", "ST-38 Starter Deck - Baroque Works", "st38"),
        Set("2027-01-29", "EB-06 Extra Booster - East Blue", "eb06"),
        Set("2027-02-26", "OP-19 Come In, World - pre-release", "op19"),
        Set("2027-03-05", "OP-19 Booster Pack - Come In, World", "op19"),
        Set("2027-04-23", "PEB-01 Premium Extra Booster - The Drawing of Your Dreams", "peb01"),
        Set("2027-04-23", "ST-39 to ST-44 Starter Decks"),
    };

    private static CalendarEvent Set(string date, string title, string? product = null) =>
        new() { Date = date, Title = title, Kind = "set", Url = product is null ? Site : $"{Site}{product}.html" };
}

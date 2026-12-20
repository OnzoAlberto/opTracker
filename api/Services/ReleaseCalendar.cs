using OpTracker.Api.Models;

namespace OpTracker.Api.Services;

/// <summary>uscite ufficiali note (sito Bandai e rivenditori, edizione inglese), importabili nel calendario dall'amministratore</summary>
public static class ReleaseCalendar
{
    private const string Site = "https://en.onepiece-cardgame.com/products/";

    public static readonly IReadOnlyList<CalendarEvent> Official = new[]
    {
        Set("2026-12-18", "ST-37 Starter Deck - The Desert Princess and the Pirates"),
        Set("2026-12-18", "ST-38 Starter Deck - Baroque Works"),
        Set("2027-01-29", "EB-06 Extra Booster - East Blue"),
        Set("2027-02-26", "OP-19 Come In, World - pre-release"),
        Set("2027-03-05", "OP-19 Booster Pack - Come In, World"),
        Set("2027-04-23", "PEB-01 Premium Extra Booster - The Drawing of Your Dreams"),
        Set("2027-04-23", "ST-39 to ST-44 Starter Decks"),
    };

    private static CalendarEvent Set(string date, string title) => new() { Date = date, Title = title, Kind = "set", Url = Site };
}

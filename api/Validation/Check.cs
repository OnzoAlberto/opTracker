using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Models;

namespace OpTracker.Api.Validation;

/// <summary>controlli sui dati in ingresso: tutto ciò che arriva dal client è non fidato</summary>
public static partial class Check
{
    [GeneratedRegex(@"^[A-Za-z0-9_.\-]{1,40}$")] private static partial Regex IdRx();
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")] private static partial Regex DateRx();
    [GeneratedRegex(@"^[A-Za-z0-9\-]{1,64}$")] private static partial Regex DeckIdRx();

    public const int MaxQty = 9999;
    public const int MaxEntries = 100_000;

    public static bool ImageId(string? s) => s != null && IdRx().IsMatch(s);
    public static bool DeckId(string? s) => s != null && DeckIdRx().IsMatch(s);
    public static bool Qty(int q) => q >= 0 && q <= MaxQty;
    public static bool Money(double v) => double.IsFinite(v) && v >= 0 && v <= 1_000_000;

    public static bool Date(string? s) =>
        s != null && DateRx().IsMatch(s) && DateOnly.TryParseExact(s, "yyyy-MM-dd", out _);

    public static string? Holding(HoldingRow h)
    {
        if (!Money(h.Buy)) return "Invalid purchase price.";
        if (h.Since != "" && !Date(h.Since)) return "Invalid date.";
        return null;
    }

    public static string? Snapshot(SnapshotRow s)
    {
        if (!Date(s.Date)) return "Invalid date.";
        if (!Money(s.Value) || !Money(s.Cost)) return "Invalid values.";
        if (s.Copies < 0 || s.Copies > 10_000_000) return "Invalid number of copies.";
        if (s.Currency.Length > 8) return "Invalid currency.";
        return null;
    }

    public static string? Deck(DeckRow d)
    {
        if (d.Name.Length > 120) return "Deck name too long (max 120 characters).";
        if (d.List.Length > 20_000) return "List too long (max 20000 characters).";
        return null;
    }

    /// <summary>un campo di carta inserito a mano: testo corto; l'immagine deve essere un indirizzo https</summary>
    public static string? CardField(string field, string? v)
    {
        if (v == null) return null;
        if (v.Length > 300) return $"{field} is too long (max 300 characters).";
        if (field == "card_image" && v.Trim() != "" &&
            !(Uri.TryCreate(v.Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps))
            return "The image must be an https address.";
        return null;
    }
}

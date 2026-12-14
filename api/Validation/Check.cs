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
        if (!Money(h.Buy)) return "Prezzo di acquisto non valido.";
        if (h.Since != "" && !Date(h.Since)) return "Data non valida.";
        return null;
    }

    public static string? Snapshot(SnapshotRow s)
    {
        if (!Date(s.Date)) return "Data non valida.";
        if (!Money(s.Value) || !Money(s.Cost)) return "Valori non validi.";
        if (s.Copies < 0 || s.Copies > 10_000_000) return "Numero di copie non valido.";
        if (s.Currency.Length > 8) return "Valuta non valida.";
        return null;
    }

    public static string? Deck(DeckRow d)
    {
        if (d.Name.Length > 120) return "Nome del mazzo troppo lungo (max 120 caratteri).";
        if (d.List.Length > 20_000) return "Lista troppo lunga (max 20000 caratteri).";
        return null;
    }

}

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
    [GeneratedRegex(@"^[A-Za-z0-9]{1,6}-\d{2,4}$")] private static partial Regex CardCodeRx();

    public const int MaxQty = 9999;
    public const int MaxEntries = 100_000;

    public static bool ImageId(string? s) => s != null && IdRx().IsMatch(s);
    public static bool CardCode(string? s) => s != null && CardCodeRx().IsMatch(s);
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

    /// <summary>apertura di buste: data valida, set corto, 1-1000 buste, spesa non negativa, nota corta</summary>
    public static string? Opening(OpeningRow o)
    {
        if (!DateOnly.TryParseExact(o.Date, "yyyy-MM-dd", out _)) return "Invalid date.";
        if (o.Set.Length is < 1 or > 40) return "Invalid set.";
        if (o.Packs is < 1 or > 1000) return "Packs must be between 1 and 1000.";
        if (double.IsNaN(o.Spent) || o.Spent < 0 || o.Spent > 1_000_000) return "Invalid amount.";
        if (o.Note.Length > 300) return "Note too long (max 300 characters).";
        return null;
    }

    /// <summary>colore impostato a mano: uno o due colori validi, restituiti nella forma del catalogo ("Red/Green"); null se non valido</summary>
    public static string? PromoColor(string? v, int max = 2)
    {
        var parts = (v ?? "").Split(new[] { ' ', '/', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (parts.Count < 1 || parts.Count > max) return null;
        var canon = new List<string>();
        foreach (var p in parts)
        {
            var c = Persistence.Db.CardColors.FirstOrDefault(x => x.Equals(p, StringComparison.OrdinalIgnoreCase));
            if (c == null) return null;
            canon.Add(c);
        }
        return string.Join("/", canon);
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

    /// <summary>evento del calendario: data valida, titolo corto, tipo noto, indirizzo https facoltativo</summary>
    public static string? Event(CalendarEvent e)
    {
        if (!Date(e.Date)) return "Invalid date.";
        if (e.Title.Trim().Length == 0 || e.Title.Length > 120) return "The title is required (max 120 characters).";
        if (!CalendarEvent.Kinds.Contains(e.Kind)) return "Invalid kind.";
        if (e.Url.Length > 300) return "The link is too long (max 300 characters).";
        if (e.Url.Trim() != "" && !(Uri.TryCreate(e.Url.Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps))
            return "The link must be an https address.";
        return null;
    }

    /// <summary>segnalazione: tipo noto, messaggio non vuoto e limitato, campi tecnici corti</summary>
    public static string? Report(BugReport r)
    {
        if (!BugReport.Kinds.Contains(r.Kind)) return "Invalid kind.";
        if (r.Message.Trim().Length == 0 || r.Message.Length > 2000) return "The message is required (max 2000 characters).";
        if (r.Contact.Length > 200 || r.Page.Length > 300 || r.Lang.Length > 16 || r.Browser.Length > 300) return "A field is too long.";
        return null;
    }
}

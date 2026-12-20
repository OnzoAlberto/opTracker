using OpTracker.Api.Models;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using OpTracker.Api.Validation;

namespace OpTracker.Api.Services;

/// <summary>
/// Verifica dei token di Supabase Auth: il token viene controllato chiamando Supabase (GET /auth/v1/user),
/// quindi funziona con qualsiasi tipo di chiave e non serve nessun segreto sul server.
/// Il risultato resta in cache per pochi minuti.
/// Per eliminare un account da Supabase serve in più la chiave di servizio (Supabase:ServiceRoleKey, solo variabile d'ambiente).
/// </summary>
public class AuthService
{
    public bool Enabled { get; }
    /// <summary>
    /// in hosting (Security:BehindProxy=true) senza login configurato l'app NON passa alla modalità locale a utente singolo
    /// (darebbe a chiunque i diritti di amministratore): le API restano chiuse finché non si impostano le chiavi Supabase
    /// </summary>
    public bool LockedDown { get; }
    public string Url { get; } = "";
    public string AnonKey { get; } = "";
    /// <summary>chiave pubblica di Cloudflare Turnstile (vuota = nessun CAPTCHA nel modulo di accesso)</summary>
    public string CaptchaSiteKey { get; } = "";
    public string? OwnerEmail { get; }
    private readonly string? _serviceKey;
    private readonly IHttpClientFactory _f;
    private readonly ConcurrentDictionary<string, (Identity id, DateTime exp)> _cache = new();
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    public AuthService(IConfiguration cfg, IHttpClientFactory f)
    {
        _f = f;
        var url = cfg["Supabase:Url"]?.Trim().TrimEnd('/');
        var key = cfg["Supabase:AnonKey"]?.Trim();
        if (!string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(key))
        {
            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Supabase:Url must start with https://");
            Enabled = true; Url = url; AnonKey = key;
        }
        LockedDown = !Enabled && cfg.GetValue<bool>("Security:BehindProxy");
        CaptchaSiteKey = cfg["Security:TurnstileSiteKey"]?.Trim() ?? "";
        _serviceKey = cfg["Supabase:ServiceRoleKey"]?.Trim();
        OwnerEmail = cfg["Security:OwnerEmail"]?.Trim();
    }

    public async Task<Identity?> Validate(string token, CancellationToken ct)
    {
        if (token.Length is < 20 or > 4096) return null;
        var k = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var now = DateTime.UtcNow;
        if (_cache.TryGetValue(k, out var hit) && hit.exp > now) return hit.id;
        try
        {
            var http = _f.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Get, Url + "/auth/v1/user");
            req.Headers.TryAddWithoutValidation("apikey", AnonKey);
            req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
            using var res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) { _cache.TryRemove(k, out _); return null; }
            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var r = doc.RootElement;
            var uid = r.TryGetProperty("id", out var i) ? i.GetString() : null;
            if (!Check.DeckId(uid)) return null; // formato uuid
            var email = r.TryGetProperty("email", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            var confirmed = r.TryGetProperty("email_confirmed_at", out var c) && c.ValueKind == JsonValueKind.String;
            var id = new Identity(uid!, email, confirmed);
            if (_cache.Count > 5000) _cache.Clear();
            _cache[k] = (id, now + Ttl);
            return id;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>dimentica i token già verificati di un utente (dopo l'eliminazione dell'account)</summary>
    public void Forget(string uid)
    {
        foreach (var kv in _cache)
            if (kv.Value.id.Uid == uid) _cache.TryRemove(kv.Key, out _);
    }

    /// <summary>elimina l'utente da Supabase Auth. Serve la chiave di servizio (Supabase:ServiceRoleKey); senza, restituisce false.</summary>
    public async Task<bool> DeleteUser(string uid, CancellationToken ct)
    {
        if (!Enabled || string.IsNullOrEmpty(_serviceKey) || !Check.DeckId(uid)) return false;
        try
        {
            var http = _f.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Delete, Url + "/auth/v1/admin/users/" + uid);
            req.Headers.TryAddWithoutValidation("apikey", _serviceKey);
            req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _serviceKey);
            using var res = await http.SendAsync(req, ct);
            return res.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public bool IsOwner(Identity id) =>
        !Enabled || (id.EmailConfirmed && !string.IsNullOrEmpty(OwnerEmail) && string.Equals(id.Email, OwnerEmail, StringComparison.OrdinalIgnoreCase));
}

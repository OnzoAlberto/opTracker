using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>
/// Verifica dei token di Supabase Auth: il token viene controllato chiamando Supabase (GET /auth/v1/user),
/// quindi funziona con qualsiasi tipo di chiave e non serve nessun segreto sul server.
/// Il risultato resta in cache per pochi minuti.
/// </summary>
class AuthService
{
    public bool Enabled { get; }
    public string Url { get; } = "";
    public string AnonKey { get; } = "";
    public string? OwnerEmail { get; }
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
                throw new InvalidOperationException("Supabase:Url deve iniziare con https://");
            Enabled = true; Url = url; AnonKey = key;
        }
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

    public bool IsOwner(Identity id) =>
        !Enabled || (id.EmailConfirmed && !string.IsNullOrEmpty(OwnerEmail) && string.Equals(id.Email, OwnerEmail, StringComparison.OrdinalIgnoreCase));
}

record Identity(string Uid, string? Email, bool EmailConfirmed);

static class HttpContextAuth
{
    public static Identity Who(this HttpContext c) => (Identity)c.Items["who"]!;
    public static UserData Me(this HttpContext c, Db db, AuthService a) => db.User(c.Who().Uid, a.IsOwner(c.Who()));
}

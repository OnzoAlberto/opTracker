using System.Text;
using Npgsql;
using NpgsqlTypes;

/// <summary>archivio di documenti JSON: su file (default) o su PostgreSQL (Supabase)</summary>
interface IBlobStore
{
    string Kind { get; }
    string? Load(string key, string user);
    void Save(string key, string json, string user);
    DateTime? Updated(string key, string user);
}

class FileBlobStore : IBlobStore
{
    private readonly string _dir;
    public FileBlobStore(string dir) { _dir = dir; Directory.CreateDirectory(dir); }
    public string Kind => "file";
    // "local" e "_global" stanno nella cartella principale (come prima); gli altri utenti in data/users/<id>/
    private string PathOf(string key, string user)
    {
        if (user is Db.Local or Db.Global) return Path.Combine(_dir, key);
        var d = Path.Combine(_dir, "users", user);
        Directory.CreateDirectory(d);
        return Path.Combine(d, key);
    }
    public string? Load(string key, string user)
    {
        var p = PathOf(key, user);
        return File.Exists(p) ? File.ReadAllText(p) : null;
    }
    public void Save(string key, string json, string user) => File.WriteAllText(PathOf(key, user), json);
    public DateTime? Updated(string key, string user)
    {
        var p = PathOf(key, user);
        return File.Exists(p) ? File.GetLastWriteTimeUtc(p) : null;
    }
}

/// <summary>una riga per documento: (user_id, key) → json. user_id è fisso finché non ci sono gli account.</summary>
class PgBlobStore : IBlobStore
{
    private readonly string _cs;
    public string Kind => "postgres";

    public PgBlobStore(string connectionString, string dataDir)
    {
        _cs = Normalize(connectionString);
        using var c = new NpgsqlConnection(_cs);
        c.Open();
        Exec(c, @"create table if not exists app_data (
                    user_id text not null,
                    key text not null,
                    data jsonb not null,
                    updated_at timestamptz not null default now(),
                    primary key (user_id, key))");
        // la tabella non deve essere raggiungibile dall'API pubblica di Supabase
        Exec(c, "alter table app_data enable row level security");
        Migrate(dataDir);
    }

    /// <summary>una tantum: copia nel database i file JSON che non hanno ancora una riga</summary>
    private void Migrate(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var name in new[] { "catalog.json", "collection.json", "wishlist.json", "holdings.json", "snapshots.json", "decks.json", "prices-cardtrader.json" })
        {
            var path = Path.Combine(dir, name);
            var owner = name is "catalog.json" or "prices-cardtrader.json" ? Db.Global : Db.Local;
            if (!File.Exists(path) || Load(name, owner) != null) continue;
            Save(name, File.ReadAllText(path), owner);
            Console.WriteLine($"[db] importato {name} nel database");
        }
    }

    public string? Load(string key, string user)
    {
        var v = LoadRaw(key, user);
        // catalogo e prezzi, salvati prima come "local", diventano condivisi
        if (v == null && user == Db.Global && LoadRaw(key, Db.Local) is { } old)
        {
            Save(key, old, Db.Global);
            return old;
        }
        return v;
    }

    private string? LoadRaw(string key, string user)
    {
        using var c = new NpgsqlConnection(_cs);
        c.Open();
        using var cmd = new NpgsqlCommand("select data::text from app_data where user_id = @u and key = @k", c);
        cmd.Parameters.AddWithValue("u", user);
        cmd.Parameters.AddWithValue("k", key);
        return cmd.ExecuteScalar() as string;
    }

    public void Save(string key, string json, string user)
    {
        using var c = new NpgsqlConnection(_cs);
        c.Open();
        using var cmd = new NpgsqlCommand(
            @"insert into app_data (user_id, key, data, updated_at) values (@u, @k, @d, now())
              on conflict (user_id, key) do update set data = excluded.data, updated_at = now()", c);
        cmd.Parameters.AddWithValue("u", user);
        cmd.Parameters.AddWithValue("k", key);
        cmd.Parameters.Add(new NpgsqlParameter("d", NpgsqlDbType.Jsonb) { Value = json });
        cmd.ExecuteNonQuery();
    }

    public DateTime? Updated(string key, string user)
    {
        using var c = new NpgsqlConnection(_cs);
        c.Open();
        using var cmd = new NpgsqlCommand("select updated_at from app_data where user_id = @u and key = @k", c);
        cmd.Parameters.AddWithValue("u", user);
        cmd.Parameters.AddWithValue("k", key);
        return cmd.ExecuteScalar() is DateTime d ? d.ToUniversalTime() : null;
    }

    private static string Q(string v) => v.IndexOfAny(new[] { ';', '"', '\'' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;

    private static void Exec(NpgsqlConnection c, string sql)
    {
        using var cmd = new NpgsqlCommand(sql, c);
        cmd.ExecuteNonQuery();
    }

    /// <summary>accetta sia l'URI di Supabase (postgresql://utente:password@host:5432/postgres) sia il formato chiave=valore</summary>
    public static string Normalize(string cs)
    {
        cs = cs.Trim();
        var m = System.Text.RegularExpressions.Regex.Match(cs, @"^postgres(?:ql)?://(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return cs;
        var rest = m.Groups[1].Value;
        var at = rest.LastIndexOf('@');
        if (at < 0) throw new FormatException("connection string non valida: manca '@'");
        var userInfo = rest[..at];
        var hostPart = rest[(at + 1)..];
        var colon = userInfo.IndexOf(':');
        var user = Uri.UnescapeDataString(colon < 0 ? userInfo : userInfo[..colon]);
        var pass = colon < 0 ? "" : Uri.UnescapeDataString(userInfo[(colon + 1)..]);
        var slash = hostPart.IndexOf('/');
        var hostPort = slash < 0 ? hostPart : hostPart[..slash];
        var db = slash < 0 ? "postgres" : hostPart[(slash + 1)..].Split('?')[0];
        var port = 5432;
        var pc = hostPort.LastIndexOf(':');
        var host = hostPort;
        if (pc >= 0 && int.TryParse(hostPort[(pc + 1)..], out var p)) { port = p; host = hostPort[..pc]; }
        var sb = new StringBuilder();
        sb.Append($"Host={host};Port={port};Username={user};Password={Q(pass)};Database={(db == "" ? "postgres" : db)};");
        sb.Append("SSL Mode=Require;Trust Server Certificate=true;Timeout=15");
        return sb.ToString();
    }
}

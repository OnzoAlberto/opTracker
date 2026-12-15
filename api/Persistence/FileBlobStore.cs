namespace OpTracker.Api.Persistence;

/// <summary>file JSON in api/data (modalità locale)</summary>
public class FileBlobStore : IBlobStore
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
    public void DeleteUser(string user)
    {
        if (user is Db.Local or Db.Global) return;
        var d = Path.Combine(_dir, "users", user);
        if (Directory.Exists(d)) Directory.Delete(d, true);
    }
    public DateTime? Updated(string key, string user)
    {
        var p = PathOf(key, user);
        return File.Exists(p) ? File.GetLastWriteTimeUtc(p) : null;
    }
}

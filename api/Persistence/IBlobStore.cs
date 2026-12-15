namespace OpTracker.Api.Persistence;

/// <summary>archivio di documenti JSON: su file (default) o su PostgreSQL (Supabase)</summary>
public interface IBlobStore
{
    string Kind { get; }
    string? Load(string key, string user);
    void Save(string key, string json, string user);
    DateTime? Updated(string key, string user);
    /// <summary>elimina tutti i documenti di un utente (mai quelli condivisi)</summary>
    void DeleteUser(string user);
}

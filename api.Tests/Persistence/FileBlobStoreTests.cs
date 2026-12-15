using OpTracker.Api.Persistence;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Persistence;

public class FileBlobStoreTests
{
    [Fact]
    public void Load_returns_null_when_the_document_does_not_exist()
    {
        using var dir = new TempDir();
        var store = new FileBlobStore(dir.Path);

        Assert.Null(store.Load("collection.json", "u1"));
        Assert.Null(store.Updated("collection.json", "u1"));
    }

    [Fact]
    public void Save_then_Load_round_trips_for_a_user()
    {
        using var dir = new TempDir();
        var store = new FileBlobStore(dir.Path);

        store.Save("collection.json", "{\"a\":1}", "u1");

        Assert.Equal("{\"a\":1}", store.Load("collection.json", "u1"));
        Assert.NotNull(store.Updated("collection.json", "u1"));
    }

    [Fact]
    public void Users_are_stored_in_separate_folders()
    {
        using var dir = new TempDir();
        var store = new FileBlobStore(dir.Path);

        store.Save("collection.json", "one", "u1");
        store.Save("collection.json", "two", "u2");

        Assert.Equal("one", store.Load("collection.json", "u1"));
        Assert.Equal("two", store.Load("collection.json", "u2"));
        Assert.True(File.Exists(Path.Combine(dir.Path, "users", "u1", "collection.json")));
    }

    [Fact]
    public void DeleteUser_removes_only_that_users_documents()
    {
        using var dir = new TempDir();
        var store = new FileBlobStore(dir.Path);
        store.Save("collection.json", "one", "u1");
        store.Save("collection.json", "two", "u2");
        store.Save("catalog.json", "[]", Db.Global);

        store.DeleteUser("u1");

        Assert.Null(store.Load("collection.json", "u1"));
        Assert.Equal("two", store.Load("collection.json", "u2"));
        Assert.Equal("[]", store.Load("catalog.json", Db.Global));
    }

    [Fact]
    public void DeleteUser_never_touches_local_or_global_documents()
    {
        using var dir = new TempDir();
        var store = new FileBlobStore(dir.Path);
        store.Save("collection.json", "{}", Db.Local);

        store.DeleteUser(Db.Local);
        store.DeleteUser(Db.Global);
        store.DeleteUser("never-existed");

        Assert.Equal("{}", store.Load("collection.json", Db.Local));
    }

    [Fact]
    public void Local_and_global_documents_live_in_the_main_folder()
    {
        using var dir = new TempDir();
        var store = new FileBlobStore(dir.Path);

        store.Save("catalog.json", "[]", Db.Global);
        store.Save("collection.json", "{}", Db.Local);

        Assert.True(File.Exists(Path.Combine(dir.Path, "catalog.json")));
        Assert.True(File.Exists(Path.Combine(dir.Path, "collection.json")));
        Assert.Equal("file", store.Kind);
    }
}

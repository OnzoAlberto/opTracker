using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Persistence;

public class DbTests
{
    private static string DataDir(TempDir dir) => Path.Combine(dir.Path, "data");

    [Fact]
    public void Starts_empty_and_uses_files_without_a_connection_string()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        Assert.Empty(db.Catalog());
        Assert.Empty(db.Prices().Prices);
    }

    [Fact]
    public void Merge_adds_cards_by_image_id_and_ignores_incomplete_rows()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        var count = db.Merge(new[]
        {
            new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Zoro" },
            new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Zoro v2" },
            new CardRow { CardSetId = "", CardImageId = "X" },
            new CardRow { CardSetId = "OP01-002", CardImageId = null },
        });

        Assert.Equal(1, count);
        Assert.Equal("Zoro v2", Assert.Single(db.Catalog()).CardName);
    }

    [Fact]
    public void Catalog_is_persisted_and_reloaded()
    {
        using var dir = new TempDir();
        TestConfig.NewDb(dir).Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001" } });

        var reloaded = TestConfig.NewDb(dir);

        Assert.Single(reloaded.Catalog());
    }

    [Fact]
    public void Prices_are_persisted_and_reloaded()
    {
        using var dir = new TempDir();
        TestConfig.NewDb(dir).SavePrices(new PricesFile { Currency = "EUR", Prices = new() { ["A"] = 1.5 } });

        Assert.Equal(1.5, TestConfig.NewDb(dir).Prices().Prices["A"]);
    }

    [Fact]
    public void Users_do_not_see_each_others_data()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        db.User("u1", false).SetQty("A", 1);

        Assert.Empty(db.User("u2", false).Collection());
        Assert.Equal(1, db.User("u1", false).Collection()["A"]);
    }

    [Fact]
    public void DeleteUser_erases_the_data_of_that_user_only()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.User("u1", false).SetQty("A", 1);
        db.User("u2", false).SetQty("B", 2);

        db.DeleteUser("u1");

        Assert.Empty(db.User("u1", false).Collection());
        Assert.Equal(2, db.User("u2", false).Collection()["B"]);
        Assert.Empty(TestConfig.NewDb(dir).User("u1", false).Collection());
    }

    [Theory]
    [InlineData(Db.Local)]
    [InlineData(Db.Global)]
    public void DeleteUser_refuses_the_shared_data(string uid)
    {
        using var dir = new TempDir();

        Assert.Throws<ArgumentException>(() => TestConfig.NewDb(dir).DeleteUser(uid));
    }

    [Fact]
    public void Owner_is_seeded_from_the_local_files_only_for_missing_keys()
    {
        using var dir = new TempDir();
        Directory.CreateDirectory(DataDir(dir));
        File.WriteAllText(Path.Combine(DataDir(dir), "collection.json"), "{\"OP01-001\":3}");
        File.WriteAllText(Path.Combine(DataDir(dir), "wishlist.json"), "{\"OP02-002\":1}");
        var db = TestConfig.NewDb(dir);

        var owner = db.User("owner", seedFromLocal: true);
        var other = db.User("other", seedFromLocal: false);

        Assert.Equal(3, owner.Collection()["OP01-001"]);
        Assert.Equal(1, owner.Wishlist()["OP02-002"]);
        Assert.Empty(other.Collection());
    }

    [Fact]
    public void User_returns_the_same_instance_even_with_parallel_requests()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        var users = Enumerable.Range(0, 32).AsParallel().Select(_ => db.User("u1", true)).ToList();

        Assert.All(users, u => Assert.Same(users[0], u));
    }

    [Fact]
    public void Meta_reports_the_card_count_and_storage_kind()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001" } });

        var json = System.Text.Json.JsonSerializer.Serialize(db.Meta());

        Assert.Contains("\"count\":1", json);
        Assert.Contains("\"storage\":\"file\"", json);
    }
}

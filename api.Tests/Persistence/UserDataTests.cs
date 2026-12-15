using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Persistence;

public class UserDataTests
{
    private static (UserData data, FileBlobStore store, TempDir dir) Create()
    {
        var dir = new TempDir();
        var store = new FileBlobStore(dir.Path);
        return (new UserData(store, "u1"), store, dir);
    }

    [Fact]
    public void SetQty_adds_updates_and_removes_cards()
    {
        var (data, _, dir) = Create();
        using var _ = dir;

        data.SetQty("OP01-001", 2);
        data.SetQty("OP01-002", 1);
        data.SetQty("OP01-001", 4);
        data.SetQty("OP01-002", 0);

        Assert.Equal(new Dictionary<string, int> { ["OP01-001"] = 4 }, data.Collection());
    }

    [Fact]
    public void Changes_are_persisted_and_reloaded_by_a_new_instance()
    {
        var (data, store, dir) = Create();
        using var _ = dir;

        data.SetQty("OP01-001", 3);
        data.SetWanted("OP02-005", 2);
        data.UpsertDeck(new DeckRow { Id = "d1", Name = "Red", List = "4xOP01-001" });

        var again = new UserData(store, "u1");
        Assert.Equal(3, again.Collection()["OP01-001"]);
        Assert.Equal(2, again.Wishlist()["OP02-005"]);
        Assert.Equal("Red", Assert.Single(again.Decks()).Name);
    }

    [Fact]
    public void ReplaceCollection_drops_entries_without_copies()
    {
        var (data, _, dir) = Create();
        using var _ = dir;
        data.SetQty("OLD", 1);

        data.ReplaceCollection(new() { ["A"] = 2, ["B"] = 0 });

        Assert.Equal(new Dictionary<string, int> { ["A"] = 2 }, data.Collection());
    }

    [Fact]
    public void Collection_returns_a_copy()
    {
        var (data, _, dir) = Create();
        using var _ = dir;
        data.SetQty("A", 1);

        data.Collection()["A"] = 99;

        Assert.Equal(1, data.Collection()["A"]);
    }

    [Fact]
    public void SetWanted_with_zero_removes_the_entry()
    {
        var (data, _, dir) = Create();
        using var _ = dir;

        data.SetWanted("A", 2);
        data.SetWanted("A", 0);

        Assert.Empty(data.Wishlist());
    }

    [Fact]
    public void SetHolding_stores_or_removes_the_purchase_price()
    {
        var (data, _, dir) = Create();
        using var _ = dir;

        data.SetHolding("A", new HoldingRow { Buy = 2.5, Since = "2026-01-01" });
        Assert.Equal(2.5, data.Holdings()["A"].Buy);

        data.SetHolding("A", new HoldingRow { Remove = true });
        Assert.Empty(data.Holdings());
    }

    [Fact]
    public void AddHoldings_does_not_overwrite_existing_entries()
    {
        var (data, _, dir) = Create();
        using var _ = dir;
        data.SetHolding("A", new HoldingRow { Buy = 5 });

        data.AddHoldings(new()
        {
            ["A"] = new HoldingRow { Buy = 1 },
            ["B"] = new HoldingRow { Buy = 2 },
        });

        Assert.Equal(5, data.Holdings()["A"].Buy);
        Assert.Equal(2, data.Holdings()["B"].Buy);
    }

    [Fact]
    public void UpsertSnapshot_replaces_the_same_day_and_keeps_dates_sorted()
    {
        var (data, _, dir) = Create();
        using var _ = dir;

        data.UpsertSnapshot(new SnapshotRow { Date = "2026-12-15", Value = 10 });
        data.UpsertSnapshot(new SnapshotRow { Date = "2026-12-13", Value = 7 });
        data.UpsertSnapshot(new SnapshotRow { Date = "2026-12-15", Value = 12 });

        var s = data.Snapshots();
        Assert.Equal(new[] { "2026-12-13", "2026-12-15" }, s.Select(x => x.Date).ToArray());
        Assert.Equal(12, s[1].Value);
    }

    [Fact]
    public void Decks_can_be_updated_and_deleted()
    {
        var (data, _, dir) = Create();
        using var _ = dir;

        data.UpsertDeck(new DeckRow { Id = "d1", Name = "One" });
        data.UpsertDeck(new DeckRow { Id = "d2", Name = "Two" });
        data.UpsertDeck(new DeckRow { Id = "d1", Name = "One v2" });
        data.DeleteDeck("d2");

        var deck = Assert.Single(data.Decks());
        Assert.Equal("One v2", deck.Name);
    }
}

using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Persistence;

public class UserQuotaTests
{
    [Fact]
    public void Collection_refuses_new_cards_past_the_limit_but_still_updates_existing_ones()
    {
        using var dir = new TempDir();
        var u = TestConfig.NewDb(dir).User("u1", false);
        u.ReplaceCollection(Enumerable.Range(0, UserData.MaxEntries).ToDictionary(i => $"C{i}", _ => 1));

        Assert.False(u.SetQty("NEW", 1));
        Assert.True(u.SetQty("C5", 3));
        Assert.True(u.SetQty("C6", 0));
        Assert.True(u.SetQty("NEW", 1));
        Assert.Equal(3, u.Collection()["C5"]);
    }

    [Fact]
    public void Snapshots_refuse_new_days_past_the_limit_but_replace_existing_ones()
    {
        using var dir = new TempDir();
        var u = TestConfig.NewDb(dir).User("u1", false);
        var start = new DateOnly(2000, 1, 1);
        for (var i = 0; i < UserData.MaxSnapshots; i++)
            Assert.True(u.UpsertSnapshot(new SnapshotRow { Date = start.AddDays(i).ToString("yyyy-MM-dd"), Value = 1 }));

        Assert.False(u.UpsertSnapshot(new SnapshotRow { Date = "2030-01-01", Value = 1 }));
        Assert.True(u.UpsertSnapshot(new SnapshotRow { Date = "2000-01-01", Value = 9 }));
    }
}

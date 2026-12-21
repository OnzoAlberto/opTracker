using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Services;

public class MemoryJanitorTests
{
    [Fact]
    public void Idle_users_are_unloaded_and_reloaded_from_storage_without_losing_data()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.User("a", false).SetQty("OP01-001", 3);
        db.User("b", false);
        Assert.Equal(2, db.CachedUsers);

        Assert.Equal(0, db.EvictIdle(TimeSpan.FromHours(6), DateTime.UtcNow));
        Assert.Equal(2, db.EvictIdle(TimeSpan.FromHours(6), DateTime.UtcNow.AddHours(7)));
        Assert.Equal(0, db.CachedUsers);
        Assert.Equal(3, db.User("a", false).Collection()["OP01-001"]);
    }

    [Fact]
    public void Recently_used_and_local_users_stay_in_memory()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.User(Db.Local, false);
        db.User("a", false);
        Assert.Equal(1, db.EvictIdle(TimeSpan.FromHours(6), DateTime.UtcNow.AddHours(7)));
        Assert.Equal(1, db.CachedUsers);
    }

    [Theory]
    [InlineData("04:00", "2026-12-22 03:00", "2026-12-22 04:00")]
    [InlineData("04:00", "2026-12-22 05:00", "2026-12-23 04:00")]
    [InlineData("25:00", "2026-12-22 05:00", null)]
    [InlineData(null, "2026-12-22 05:00", null)]
    public void NextRestart_picks_the_next_occurrence(string? hhmm, string now, string? expected)
    {
        var r = MemoryJanitor.NextRestart(hhmm, DateTime.Parse(now));
        Assert.Equal(expected is null ? null : DateTime.Parse(expected), r);
    }
}

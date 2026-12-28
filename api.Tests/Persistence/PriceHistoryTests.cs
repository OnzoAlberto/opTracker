using System.Text.Json;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Persistence;

public class PriceHistoryTests
{
    private static PricesFile Prices(string day, double p) =>
        new() { UpdatedAt = DateTime.Parse(day + "T10:00:00Z").ToUniversalTime(), Prices = new() { ["OP01-001"] = p, ["OP01-001_p1"] = 9 } };

    private static JsonElement Versions(object history) => JsonSerializer.SerializeToElement(history).GetProperty("versions");

    [Fact]
    public void Only_changes_are_recorded_and_the_same_day_replaces_the_point()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[]
        {
            new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "A" },
            new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001_p1", CardName = "A" },
        });

        db.SavePrices(Prices("2026-12-01", 1.0));
        db.SavePrices(Prices("2026-12-02", 1.0));   // invariato: nessun nuovo punto
        db.SavePrices(Prices("2026-12-03", 2.5));
        db.SavePrices(Prices("2026-12-03", 2.6));   // stesso giorno: sostituisce

        var v = Versions(db.PriceHistory("op01-001"));
        Assert.Equal(2, v.GetArrayLength());
        var basePoints = v[0].GetProperty("points");
        Assert.Equal(2, basePoints.GetArrayLength());
        Assert.Equal("2026-12-03", basePoints[1].GetProperty("d").GetString());
        Assert.Equal(2.6, basePoints[1].GetProperty("p").GetDouble());
        Assert.Equal(1, v[1].GetProperty("points").GetArrayLength());
    }

    [Fact]
    public void Changes_give_the_price_of_n_days_ago_only_for_versions_that_moved()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[]
        {
            new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "A" },
            new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001_p1", CardName = "A" },
        });
        db.SavePrices(Prices("2026-12-01", 20));
        db.SavePrices(Prices("2026-12-10", 50));
        var now = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);

        var week = db.PriceChanges(7, now);      // riferimento: 4 dicembre -> 20
        Assert.Equal(20, week["OP01-001"]);
        Assert.False(week.ContainsKey("OP01-001_p1"));   // prezzo sempre 9: nessuna variazione
        Assert.Empty(db.PriceChanges(1, now));    // ieri era già 50
    }

    [Fact]
    public void History_survives_a_restart()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "A" } });
        db.SavePrices(Prices("2026-12-01", 1.0));

        var again = TestConfig.NewDb(dir);

        Assert.Equal(1, Versions(again.PriceHistory("OP01-001"))[0].GetProperty("points").GetArrayLength());
    }

    [Fact]
    public void Auto_sync_is_due_after_23_hours_or_without_prices()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

        Assert.True(PriceAutoSync.IsDue(null, now));
        Assert.True(PriceAutoSync.IsDue(now.AddHours(-24), now));
        Assert.False(PriceAutoSync.IsDue(now.AddHours(-2), now));
    }
}

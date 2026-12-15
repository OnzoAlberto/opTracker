using OpTracker.Api.Models;
using OpTracker.Api.Validation;
using Xunit;

namespace OpTracker.Api.Tests.Validation;

public class CheckTests
{
    [Theory]
    [InlineData("OP01-001", true)]
    [InlineData("OP01-001_p1", true)]
    [InlineData("a.b-c_9", true)]
    [InlineData("", false)]
    [InlineData("a b", false)]
    [InlineData("../etc/passwd", false)]
    [InlineData("<script>", false)]
    public void ImageId_accepts_only_safe_identifiers(string id, bool expected) =>
        Assert.Equal(expected, Check.ImageId(id));

    [Fact]
    public void ImageId_rejects_null_and_too_long_values()
    {
        Assert.False(Check.ImageId(null));
        Assert.False(Check.ImageId(new string('a', 41)));
        Assert.True(Check.ImageId(new string('a', 40)));
    }

    [Theory]
    [InlineData("3f2b8c1e-aaaa-bbbb-cccc-123456789012", true)]
    [InlineData("abc-1", true)]
    [InlineData("has space", false)]
    [InlineData("under_score", false)]
    [InlineData("", false)]
    public void DeckId_accepts_uuid_like_values(string id, bool expected) =>
        Assert.Equal(expected, Check.DeckId(id));

    [Theory]
    [InlineData(0, true)]
    [InlineData(9999, true)]
    [InlineData(-1, false)]
    [InlineData(10000, false)]
    public void Qty_is_limited_to_a_sane_range(int qty, bool expected) =>
        Assert.Equal(expected, Check.Qty(qty));

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(12.5, true)]
    [InlineData(1_000_000.0, true)]
    [InlineData(-0.01, false)]
    [InlineData(1_000_000.01, false)]
    [InlineData(double.NaN, false)]
    [InlineData(double.PositiveInfinity, false)]
    public void Money_must_be_finite_and_in_range(double value, bool expected) =>
        Assert.Equal(expected, Check.Money(value));

    [Theory]
    [InlineData("2026-12-15", true)]
    [InlineData("2024-02-29", true)]
    [InlineData("2026-02-30", false)]
    [InlineData("2026-1-1", false)]
    [InlineData("15/12/2026", false)]
    [InlineData("", false)]
    public void Date_requires_a_real_iso_date(string date, bool expected) =>
        Assert.Equal(expected, Check.Date(date));

    [Fact]
    public void Holding_accepts_empty_date_and_valid_price()
    {
        Assert.Null(Check.Holding(new HoldingRow { Buy = 2.5, Since = "" }));
        Assert.Null(Check.Holding(new HoldingRow { Buy = 0, Since = "2026-01-01" }));
    }

    [Fact]
    public void Holding_rejects_bad_price_or_date()
    {
        Assert.NotNull(Check.Holding(new HoldingRow { Buy = -1 }));
        Assert.NotNull(Check.Holding(new HoldingRow { Buy = 1, Since = "yesterday" }));
    }

    [Fact]
    public void Snapshot_validates_every_field()
    {
        var ok = new SnapshotRow { Date = "2026-12-15", Value = 10, Cost = 5, Copies = 3, Currency = "EUR" };
        Assert.Null(Check.Snapshot(ok));

        Assert.NotNull(Check.Snapshot(new SnapshotRow { Date = "x", Currency = "EUR" }));
        Assert.NotNull(Check.Snapshot(new SnapshotRow { Date = "2026-12-15", Value = -1, Currency = "EUR" }));
        Assert.NotNull(Check.Snapshot(new SnapshotRow { Date = "2026-12-15", Copies = -1, Currency = "EUR" }));
        Assert.NotNull(Check.Snapshot(new SnapshotRow { Date = "2026-12-15", Currency = "TOO-LONG-CURRENCY" }));
    }

    [Fact]
    public void Deck_limits_name_and_list_length()
    {
        Assert.Null(Check.Deck(new DeckRow { Name = new string('a', 120), List = new string('b', 20_000) }));
        Assert.NotNull(Check.Deck(new DeckRow { Name = new string('a', 121) }));
        Assert.NotNull(Check.Deck(new DeckRow { List = new string('b', 20_001) }));
    }
}

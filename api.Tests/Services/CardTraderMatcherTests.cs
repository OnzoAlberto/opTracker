using OpTracker.Api.Services;
using Xunit;

namespace OpTracker.Api.Tests.Services;

public class CardTraderMatcherTests
{
    [Theory]
    [InlineData("OP-04: Kingdoms of Intrigue", "Kingdoms of Intrigue", true)]
    [InlineData("PRB-01: The Best - Premium Booster", "Premium Booster -The Best-", true)]
    [InlineData("OP-13: Carrying On His Will", "Carrying on his Will", true)]
    [InlineData("OP-02: Paramount War", "Kingdoms of Intrigue", false)]
    public void Set_names_are_compared_by_their_words(string expansion, string setName, bool same) =>
        Assert.Equal(same, CardTraderMatcher.Similarity(setName, expansion) >= 0.75);

    [Fact]
    public void Op09_118_versions_are_matched_by_set_then_by_price()
    {
        var cat = new CatalogVersion[]
        {
            new("OP09-118_p1", "Emperors in the New World", 43.25),
            new("OP09-118_p2", "Emperors in the New World", 5500),
            new("OP09-118_p3", "Carrying On His Will", 125.27),
        };
        var bps = new Blueprint[]
        {
            new(1, "OP-09: Emperors in the New World", 18.27),
            new(2, "OP-09: Emperors in the New World", 6500.64),
            new(3, "OP-13: Carrying On His Will", 92.64),
        };

        var r = CardTraderMatcher.Match(cat, bps, bySet: true);

        Assert.Equal(18.27, r.Assigned.Single(a => a.ImageId == "OP09-118_p1").Price);
        Assert.Equal(6500.64, r.Assigned.Single(a => a.ImageId == "OP09-118_p2").Price);
        Assert.Equal(92.64, r.Assigned.Single(a => a.ImageId == "OP09-118_p3").Price);
        Assert.Empty(r.Issues);
    }

    [Fact]
    public void Op02_004_parallels_follow_their_set_even_when_prices_would_suggest_another_order()
    {
        var cat = new CatalogVersion[]
        {
            new("OP02-004_p1", "Paramount War", 9.75),
            new("OP02-004_p2", "Kingdoms of Intrigue", 108.21),
            new("OP02-004_p4", "Premium Booster -The Best-", 5.74),
        };
        var bps = new Blueprint[]
        {
            new(10, "OP-04: Kingdoms of Intrigue", 45.58),
            new(11, "PRB-01: The Best - Premium Booster", 4.10),
            new(12, "OP-02: Paramount War", 5.11),
        };

        var r = CardTraderMatcher.Match(cat, bps, bySet: true);

        Assert.Equal(new[] { 12, 10, 11 }, new[] { "OP02-004_p1", "OP02-004_p2", "OP02-004_p4" }.Select(id => r.Assigned.Single(a => a.ImageId == id).BlueprintId));
        Assert.All(r.Assigned, a => Assert.Equal("set", a.How));
    }

    [Fact]
    public void Different_counts_never_shift_prices_onto_the_wrong_version()
    {
        // 2 versioni nel catalogo, 3 blueprint: la versione da 5 € non deve prendere i 200 € di un'altra
        var cat = new CatalogVersion[] { new("X-001_p1", "Alpha", 5), new("X-001_p2", "Beta", 210) };
        var bps = new Blueprint[] { new(1, "ZZ: Gamma", 4.5), new(2, "ZZ: Delta", 190), new(3, "ZZ: Epsilon", 900) };

        var r = CardTraderMatcher.Match(cat, bps, bySet: true);

        Assert.Equal(4.5, r.Assigned.Single(a => a.ImageId == "X-001_p1").Price);
        Assert.Equal(190, r.Assigned.Single(a => a.ImageId == "X-001_p2").Price);
        Assert.Single(r.Issues);   // il blueprint da 900 resta senza versione e viene segnalato
    }

    [Fact]
    public void Nothing_close_in_price_means_no_assignment()
    {
        var cat = new CatalogVersion[] { new("X-002_p1", "Alpha", 5), new("X-002_p2", "Beta", 6) };
        var bps = new Blueprint[] { new(1, "Q", 300), new(2, "R", 400), new(3, "S", 500) };

        var r = CardTraderMatcher.Match(cat, bps, bySet: true);

        Assert.Empty(r.Assigned);
        Assert.Single(r.Issues);
    }

    [Fact]
    public void Same_count_but_huge_price_gap_is_reported()
    {
        var cat = new CatalogVersion[] { new("X-003_pm1", "Promo", 5232.56) };
        var bps = new Blueprint[] { new(1, "One Piece Promos", 30.4) };

        var r = CardTraderMatcher.Match(cat, bps, bySet: false);

        Assert.Single(r.Assigned);
        Assert.Single(r.Issues);
    }
}

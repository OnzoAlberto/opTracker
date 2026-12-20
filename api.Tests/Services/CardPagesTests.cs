using OpTracker.Api.Models;
using OpTracker.Api.Services;
using Xunit;

namespace OpTracker.Api.Tests.Services;

public class CardPagesTests
{
    private static CardRow Row(string setId, string imageId, string name = "Zoro", string type = "Character", string rarity = "SR") =>
        new() { CardSetId = setId, CardImageId = imageId, CardName = name, SetName = "Romance Dawn", Rarity = rarity, CardType = type, CardColor = "Green", CardCost = "5", CardPower = "6000", MarketPrice = "12.34" };

    [Fact]
    public void Build_groups_versions_under_one_code()
    {
        var cards = CardPages.Build(new[] { Row("OP01-025", "OP01-025_p1", rarity: "SR"), Row("OP01-025", "OP01-025", rarity: "R"), Row("OP01-026", "OP01-026") });

        var c = cards["OP01-025"];
        Assert.Equal(2, cards.Count);
        Assert.Equal(new[] { "Base", "Alternative art P1" }, c.Versions.Select(v => v.Label));
        Assert.Equal("OP01", c.SetKey);
    }

    [Fact]
    public void Build_skips_rows_with_odd_codes()
    {
        var cards = CardPages.Build(new[] { Row("../x", "a"), Row("", "b"), Row("OP01-001", "") });

        Assert.Empty(cards);
    }

    [Fact]
    public void Card_page_has_content_canonical_neighbours_and_no_prices()
    {
        var card = CardPages.Build(new[] { Row("OP01-025", "OP01-025", "<b>Zoro</b>") })["OP01-025"];
        var prev = new SetPages.CardInfo("OP01-024", "A", "C", "Character", "Red");

        var html = CardPages.CardPage("https://x.example", card, prev, null);

        Assert.Contains("<link rel=\"canonical\" href=\"https://x.example/cards/op01-025\">", html);
        Assert.Contains("&lt;b&gt;Zoro&lt;/b&gt;", html);
        Assert.DoesNotContain("<b>Zoro</b>", html);
        Assert.Contains("href=\"/cards/op01-024\"", html);
        Assert.Contains("href=\"/sets/op01\"", html);
        Assert.DoesNotContain("12.34", html);
    }

    [Fact]
    public void Leaders_page_lists_leaders_and_sitemap_has_all_cards()
    {
        var cards = CardPages.Build(new[] { Row("OP01-001", "OP01-001", "Luffy", "Leader"), Row("OP01-002", "OP01-002") }).Values.ToList();

        Assert.Contains("/cards/op01-001", CardPages.LeadersPage("https://x.example", cards.Where(c => c.IsLeader).ToList()));
        var xml = CardPages.Sitemap("https://x.example", cards, new DateTime(2026, 1, 2));
        Assert.Contains("<loc>https://x.example/cards/op01-002</loc>", xml);
        Assert.Contains("<lastmod>2026-01-02</lastmod>", xml);
    }
}

using OpTracker.Api.Models;
using OpTracker.Api.Services;
using Xunit;

namespace OpTracker.Api.Tests.Services;

public class SetPagesTests
{
    private static CardRow Card(string setId, string imageId, string name = "Card", string setName = "Romance Dawn", string? price = null, string rarity = "C") =>
        new() { CardSetId = setId, CardImageId = imageId, CardName = name, SetName = setName, MarketPrice = price, Rarity = rarity, CardType = "Character", CardColor = "Red" };

    private static PricesFile NoPrices() => new();

    [Fact]
    public void Build_groups_the_base_cards_by_code_prefix_in_natural_order()
    {
        var sets = SetPages.Build(new[]
        {
            Card("OP10-001", "OP10-001"), Card("OP02-002", "OP02-002"), Card("OP02-010", "OP02-010"), Card("OP02-009", "OP02-009"),
            Card("ST01-001", "ST01-001"), Card("EB01-001", "EB01-001"),
        }, NoPrices());

        Assert.Equal(new[] { "EB01", "OP02", "OP10", "ST01" }, sets.Select(s => s.Key));
        Assert.Equal(new[] { "OP02-002", "OP02-009", "OP02-010" }, sets.Single(s => s.Key == "OP02").Cards.Select(c => c.Code));
    }

    [Fact]
    public void Build_ignores_alt_arts_and_rows_without_ids()
    {
        var sets = SetPages.Build(new[]
        {
            Card("OP01-001", "OP01-001", "Zoro"),
            Card("OP01-001", "OP01-001_p1", "Zoro (Parallel)"),
            Card("OP01-002", "OP01-002_r1"),
            Card("", "X"),
            Card("OP01-003", ""),
        }, NoPrices());

        var card = Assert.Single(Assert.Single(sets).Cards);
        Assert.Equal("Zoro", card.Name);
    }

    [Fact]
    public void Build_uses_the_most_common_set_name()
    {
        var sets = SetPages.Build(new[]
        {
            Card("OP01-001", "OP01-001", setName: "Romance Dawn"), Card("OP01-002", "OP01-002", setName: "Romance Dawn"),
            Card("OP01-003", "OP01-003", setName: "Other"),
        }, NoPrices());

        Assert.Equal("Romance Dawn", Assert.Single(sets).Name);
    }

    [Fact]
    public void Prices_prefer_cardtrader_then_the_market_price()
    {
        var prices = new PricesFile { Currency = "EUR", Prices = new() { ["OP01-001"] = 1.5 } };

        var cards = Assert.Single(SetPages.Build(new[] { Card("OP01-001", "OP01-001", price: "9.99"), Card("OP01-002", "OP01-002", price: "2.5"), Card("OP01-003", "OP01-003") }, prices)).Cards;

        Assert.Equal("€1.50", cards[0].Price);
        Assert.Equal("$2.50", cards[1].Price);
        Assert.Equal("", cards[2].Price);
    }

    [Fact]
    public void Set_page_has_title_canonical_content_and_neighbours_and_escapes_html()
    {
        var sets = SetPages.Build(new[]
        {
            Card("OP01-001", "OP01-001", "<script>alert(1)</script> \"Zoro\""), Card("OP02-001", "OP02-001"), Card("OP03-001", "OP03-001"),
        }, NoPrices());

        var html = SetPages.SetPage("https://x.example", sets[1], sets[0], sets[2]);
        var first = SetPages.SetPage("https://x.example", sets[0], null, sets[1]);

        Assert.Contains("<title>Romance Dawn (OP-02) card list and prices | One Piece Collection</title>", html);
        Assert.Contains("<link rel=\"canonical\" href=\"https://x.example/sets/op02\">", html);
        Assert.Contains("<h1>Romance Dawn (OP-02)</h1>", html);
        Assert.Contains("href=\"/sets/op01\"", html);
        Assert.Contains("href=\"/sets/op03\"", html);
        Assert.Contains("href=\"/?set=OP02\"", html);
        Assert.DoesNotContain("<script>", first);
        Assert.Contains("&lt;script&gt;", first);
    }

    [Fact]
    public void Index_lists_every_set()
    {
        var sets = SetPages.Build(new[] { Card("OP01-001", "OP01-001"), Card("ST01-001", "ST01-001", setName: "Starter Deck 1") }, NoPrices());

        var html = SetPages.IndexPage("https://x.example", sets);

        Assert.Contains("href=\"/sets/op01\"", html);
        Assert.Contains("href=\"/sets/st01\"", html);
        Assert.Contains("https://x.example/sets", html);
    }

    [Fact]
    public void Sitemap_lists_the_index_and_every_set_with_absolute_urls()
    {
        var sets = SetPages.Build(new[] { Card("OP01-001", "OP01-001"), Card("OP02-001", "OP02-001") }, NoPrices());

        var xml = SetPages.Sitemap("https://x.example", sets, new DateTime(2026, 12, 16));

        Assert.Contains("<loc>https://x.example/sets</loc>", xml);
        Assert.Contains("<loc>https://x.example/sets/op01</loc>", xml);
        Assert.Contains("<loc>https://x.example/sets/op02</loc>", xml);
        Assert.Contains("<lastmod>2026-12-16</lastmod>", xml);
    }
}

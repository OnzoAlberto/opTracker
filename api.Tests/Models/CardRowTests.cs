using System.Text.Json;
using OpTracker.Api.Models;
using Xunit;

namespace OpTracker.Api.Tests.Models;

public class CardRowTests
{
    private static CardRow Parse(string json) => CardRow.From(JsonDocument.Parse(json).RootElement);

    [Fact]
    public void From_reads_string_properties()
    {
        var c = Parse("""{"card_set_id":"OP01-001","card_image_id":"OP01-001_p1","card_name":"Zoro","rarity":"SR"}""");

        Assert.Equal("OP01-001", c.CardSetId);
        Assert.Equal("OP01-001_p1", c.CardImageId);
        Assert.Equal("Zoro", c.CardName);
        Assert.Equal("SR", c.Rarity);
    }

    [Fact]
    public void From_converts_numbers_to_text_and_ignores_missing_or_null_values()
    {
        var c = Parse("""{"card_cost":3,"market_price":1.5,"card_power":null}""");

        Assert.Equal("3", c.CardCost);
        Assert.Equal("1.5", c.MarketPrice);
        Assert.Null(c.CardPower);
        Assert.Null(c.CardName);
    }
}

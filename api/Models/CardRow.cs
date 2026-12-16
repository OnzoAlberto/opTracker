using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

public class CardRow
{
    [JsonPropertyName("card_set_id")] public string? CardSetId { get; set; }
    [JsonPropertyName("card_image_id")] public string? CardImageId { get; set; }
    [JsonPropertyName("card_name")] public string? CardName { get; set; }
    [JsonPropertyName("set_name")] public string? SetName { get; set; }
    [JsonPropertyName("rarity")] public string? Rarity { get; set; }
    [JsonPropertyName("card_color")] public string? CardColor { get; set; }
    [JsonPropertyName("card_type")] public string? CardType { get; set; }
    [JsonPropertyName("card_image")] public string? CardImage { get; set; }
    [JsonPropertyName("card_cost")] public string? CardCost { get; set; }
    [JsonPropertyName("card_power")] public string? CardPower { get; set; }
    [JsonPropertyName("counter_amount")] public string? CounterAmount { get; set; }
    [JsonPropertyName("attribute")] public string? Attribute { get; set; }
    [JsonPropertyName("sub_types")] public string? SubTypes { get; set; }
    [JsonPropertyName("market_price")] public string? MarketPrice { get; set; }

    /// <summary>copia senza prezzo, per chi non ha un account</summary>
    public CardRow WithoutPrice()
    {
        var c = (CardRow)MemberwiseClone();
        c.MarketPrice = null;
        return c;
    }

    private static string? S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null
            ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString())
            : null;

    public static CardRow From(JsonElement e) => new()
    {
        CardSetId = S(e, "card_set_id"),
        CardImageId = S(e, "card_image_id"),
        CardName = S(e, "card_name"),
        SetName = S(e, "set_name"),
        Rarity = S(e, "rarity"),
        CardColor = S(e, "card_color"),
        CardType = S(e, "card_type"),
        CardImage = S(e, "card_image"),
        CardCost = S(e, "card_cost"),
        CardPower = S(e, "card_power"),
        CounterAmount = S(e, "counter_amount"),
        Attribute = S(e, "attribute"),
        SubTypes = S(e, "sub_types"),
        MarketPrice = S(e, "market_price"),
    };
}

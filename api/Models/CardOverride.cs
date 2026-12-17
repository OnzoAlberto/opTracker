using System.Text.Json.Serialization;

namespace OpTracker.Api.Models;

/// <summary>
/// segna le carte toccate a mano. Il valore "mio" sta nel catalogo; qui si ricorda, per ogni campo modificato,
/// l'ultimo valore visto dalle API (<see cref="Edits"/>) e, se le API lo hanno cambiato dopo, il nuovo valore (<see cref="Conflicts"/>)
/// </summary>
public class CardOverride
{
    /// <summary>carta creata a mano: le API non la conoscono (ancora)</summary>
    [JsonPropertyName("custom")] public bool Custom { get; set; }
    /// <summary>campo → ultimo valore delle API (null se non c'era)</summary>
    [JsonPropertyName("edits")] public Dictionary<string, string?> Edits { get; set; } = new();
    /// <summary>campo → valore attuale delle API, diverso sia dal mio sia da quello che avevo visto</summary>
    [JsonPropertyName("conflicts")] public Dictionary<string, string?> Conflicts { get; set; } = new();
}

public record OverrideField(string Field, string? Mine, string? Api, bool Conflict);

public record OverrideCard(string ImageId, string? SetId, string? Name, string? SetName, bool Custom, List<OverrideField> Fields);

public class ResolveInput
{
    public string Field { get; set; } = "";
    /// <summary>"api": allinea al valore delle API; "mine": tiene il mio (eventualmente corretto in <see cref="Value"/>)</summary>
    public string Action { get; set; } = "";
    public string? Value { get; set; }
}

/// <summary>campi del catalogo modificabili a mano, con i nomi del JSON</summary>
public static class CardFields
{
    public static readonly string[] Editable =
    {
        "card_name", "set_name", "rarity", "card_color", "card_type", "card_image",
        "card_cost", "card_power", "counter_amount", "attribute", "sub_types",
    };

    public static string? Norm(string? v)
    {
        v = v?.Trim();
        return string.IsNullOrEmpty(v) ? null : v;
    }

    public static string? Get(CardRow c, string f) => f switch
    {
        "card_name" => c.CardName,
        "set_name" => c.SetName,
        "rarity" => c.Rarity,
        "card_color" => c.CardColor,
        "card_type" => c.CardType,
        "card_image" => c.CardImage,
        "card_cost" => c.CardCost,
        "card_power" => c.CardPower,
        "counter_amount" => c.CounterAmount,
        "attribute" => c.Attribute,
        "sub_types" => c.SubTypes,
        _ => null,
    };

    public static void Set(CardRow c, string f, string? v)
    {
        switch (f)
        {
            case "card_name": c.CardName = v; break;
            case "set_name": c.SetName = v; break;
            case "rarity": c.Rarity = v; break;
            case "card_color": c.CardColor = v; break;
            case "card_type": c.CardType = v; break;
            case "card_image": c.CardImage = v; break;
            case "card_cost": c.CardCost = v; break;
            case "card_power": c.CardPower = v; break;
            case "counter_amount": c.CounterAmount = v; break;
            case "attribute": c.Attribute = v; break;
            case "sub_types": c.SubTypes = v; break;
        }
    }

    public static CardRow Clone(CardRow c) => new()
    {
        CardSetId = c.CardSetId, CardImageId = c.CardImageId, CardName = c.CardName, SetName = c.SetName,
        Rarity = c.Rarity, CardColor = c.CardColor, CardType = c.CardType, CardImage = c.CardImage,
        CardCost = c.CardCost, CardPower = c.CardPower, CounterAmount = c.CounterAmount,
        Attribute = c.Attribute, SubTypes = c.SubTypes, MarketPrice = c.MarketPrice,
    };
}

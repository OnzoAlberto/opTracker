using OpTracker.Api.Models;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Persistence;

public class CatalogOverridesTests
{
    private static CardRow Api(string name = "Zoro", string? cost = "3") =>
        new() { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = name, CardCost = cost, CardColor = "Red" };

    [Fact]
    public void A_created_card_survives_an_import_that_does_not_know_it()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        Assert.True(db.CreateCard(new CardRow { CardSetId = "ST38-001", CardImageId = "ST38-001", CardName = "Nuova" }));

        db.Merge(new[] { Api() });

        Assert.Equal(2, db.Catalog().Count);
        Assert.True(db.Catalog().Any(c => c.CardImageId == "ST38-001"));
        Assert.True(db.Overrides().Single().Custom);
    }

    [Fact]
    public void Creating_an_existing_id_is_refused_and_deleting_only_works_on_created_cards()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });

        Assert.False(db.CreateCard(new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "x" }));
        Assert.False(db.DeleteCard("OP01-001"));
        Assert.True(db.CreateCard(new CardRow { CardSetId = "ST38-001", CardImageId = "ST38-001", CardName = "n" }));
        Assert.True(db.DeleteCard("ST38-001"));
        Assert.Single(db.Catalog());
    }

    [Fact]
    public void An_edited_field_keeps_my_value_when_the_api_has_not_changed()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });
        db.EditCard("OP01-001", new Dictionary<string, string?> { ["card_name"] = "Roronoa Zoro" });

        db.Merge(new[] { Api() });

        Assert.Equal("Roronoa Zoro", db.Catalog().Single().CardName);
        Assert.False(db.Overrides().Single().Fields.Single().Conflict);
    }

    [Fact]
    public void Other_fields_still_follow_the_api()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });
        db.EditCard("OP01-001", new Dictionary<string, string?> { ["card_name"] = "Mio" });

        db.Merge(new[] { Api(cost: "4") });

        var c = db.Catalog().Single();
        Assert.Equal("Mio", c.CardName);
        Assert.Equal("4", c.CardCost);
    }

    [Fact]
    public void When_the_api_changes_a_field_I_edited_a_conflict_appears_and_my_value_stays()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });
        db.EditCard("OP01-001", new Dictionary<string, string?> { ["card_name"] = "Mio" });

        db.Merge(new[] { Api(name: "Zoro Nuovo") });

        Assert.Equal("Mio", db.Catalog().Single().CardName);
        var f = db.Overrides().Single().Fields.Single();
        Assert.True(f.Conflict);
        Assert.Equal("Zoro Nuovo", f.Api);
        Assert.Equal("Mio", f.Mine);
    }

    [Fact]
    public void Resolving_with_api_aligns_the_value_and_clears_the_override()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });
        db.EditCard("OP01-001", new Dictionary<string, string?> { ["card_name"] = "Mio" });
        db.Merge(new[] { Api(name: "Zoro Nuovo") });

        Assert.True(db.ResolveCard("OP01-001", "card_name", "api", null));

        Assert.Equal("Zoro Nuovo", db.Catalog().Single().CardName);
        Assert.Empty(db.Overrides());
    }

    [Fact]
    public void Resolving_with_mine_stops_the_conflict_until_the_api_changes_again()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });
        db.EditCard("OP01-001", new Dictionary<string, string?> { ["card_name"] = "Mio" });
        db.Merge(new[] { Api(name: "Zoro Nuovo") });

        db.ResolveCard("OP01-001", "card_name", "mine", "Mio corretto");
        db.Merge(new[] { Api(name: "Zoro Nuovo") });

        Assert.Equal("Mio corretto", db.Catalog().Single().CardName);
        Assert.False(db.Overrides().Single().Fields.Single().Conflict);

        db.Merge(new[] { Api(name: "Ancora diverso") });
        Assert.True(db.Overrides().Single().Fields.Single().Conflict);
    }

    [Fact]
    public void When_the_api_catches_up_with_my_value_the_override_disappears()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });
        db.EditCard("OP01-001", new Dictionary<string, string?> { ["card_name"] = "Mio" });

        db.Merge(new[] { Api(name: "Mio") });

        Assert.Empty(db.Overrides());
    }

    [Fact]
    public void A_created_card_that_the_api_later_provides_conflicts_only_where_values_differ()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.CreateCard(new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Mio", CardColor = "Red" });

        db.Merge(new[] { Api() });

        var o = db.Overrides().Single();
        Assert.False(o.Custom);
        Assert.Equal("card_name", o.Fields.Single().Field);
        Assert.True(o.Fields.Single().Conflict);
    }

    [Fact]
    public void Overrides_are_persisted_and_reloaded()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { Api() });
        db.EditCard("OP01-001", new Dictionary<string, string?> { ["card_name"] = "Mio" });

        var reloaded = TestConfig.NewDb(dir);

        Assert.Single(reloaded.Overrides());
        Assert.Equal("Mio", reloaded.Catalog().Single().CardName);
    }
}

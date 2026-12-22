using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class AdminPromoColorsControllerTests
{
    private static readonly Identity Owner = new("owner-id", "owner@example.com", true);
    private static readonly Identity Guest = new("guest-id", "guest@example.com", true);

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static AdminPromoColorsController As(Db db, Identity who) => new AdminPromoColorsController(db, AuthOn()).WithUser(who);

    private static Db WithPromos(TempDir dir)
    {
        var db = TestConfig.NewDb(dir);
        db.Merge(new[]
        {
            new CardRow { CardSetId = "P-001", CardImageId = "P-001", CardName = "Promo senza colore" },
            new CardRow { CardSetId = "P-001", CardImageId = "P-001_p1", CardName = "Promo senza colore" },
            new CardRow { CardSetId = "P-002", CardImageId = "P-002", CardName = "Promo rossa", CardColor = "Red" },
            new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Base", CardColor = "Red" },
        });
        return db;
    }

    [Fact]
    public void Regular_users_cannot_use_any_endpoint()
    {
        using var dir = new TempDir();
        var c = As(TestConfig.NewDb(dir), Guest);
        Assert.Equal(403, c.List().StatusOf());
        Assert.Equal(403, c.Set("P-001", new PromoColorInput { Color = "Red" }).StatusOf());
        Assert.Equal(403, c.Remove("P-001").StatusOf());
    }

    [Fact]
    public void Lists_codes_without_any_color_and_the_ones_already_set()
    {
        using var dir = new TempDir();
        var db = WithPromos(dir);
        var c = As(db, Owner);

        var view = Assert.IsType<PromoColorsView>(Assert.IsType<OkObjectResult>(c.List()).Value);
        Assert.Equal(new[] { "P-001" }, view.Missing.Select(m => m.Code));
        Assert.Empty(view.Entries);

        Assert.IsType<NoContentResult>(c.Set("p-001", new PromoColorInput { Color = "red green" }));
        view = Assert.IsType<PromoColorsView>(Assert.IsType<OkObjectResult>(c.List()).Value);
        Assert.Empty(view.Missing);
        Assert.Equal("Red/Green", Assert.Single(view.Entries).Color);
    }

    [Fact]
    public void The_color_is_applied_to_every_version_without_color_and_never_overrides_a_real_one()
    {
        using var dir = new TempDir();
        var db = WithPromos(dir);
        As(db, Owner).Set("P-001", new PromoColorInput { Color = "Blue" });
        As(db, Owner).Set("OP01-001", new PromoColorInput { Color = "Green" });

        var cat = db.Catalog().ToDictionary(x => x.CardImageId!);
        Assert.Equal("Blue", cat["P-001"].CardColor);
        Assert.Equal("Blue", cat["P-001_p1"].CardColor);
        Assert.Equal("Red", cat["OP01-001"].CardColor);

        As(db, Owner).Remove("P-001");
        Assert.All(db.Catalog().Where(x => x.CardSetId == "P-001"), x => Assert.Null(x.CardColor));
    }

    [Fact]
    public void Colors_survive_a_restart()
    {
        using var dir = new TempDir();
        As(WithPromos(dir), Owner).Set("P-001", new PromoColorInput { Color = "Purple" });
        Assert.Equal("Purple", Assert.Single(TestConfig.NewDb(dir).PromoColors().Entries).Color);
    }

    [Theory]
    [InlineData("", "Red")]
    [InlineData("../x", "Red")]
    [InlineData("P-001", "")]
    [InlineData("P-001", "Pink")]
    [InlineData("P-001", "Red Green Blue")]
    public void Rejects_invalid_codes_and_colors(string code, string color)
    {
        using var dir = new TempDir();
        var c = As(TestConfig.NewDb(dir), Owner);
        Assert.Equal(400, c.Set(code, new PromoColorInput { Color = color }).StatusOf());
    }
}

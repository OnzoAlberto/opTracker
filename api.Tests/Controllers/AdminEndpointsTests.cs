using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

/// <summary>catalogo e prezzi sono condivisi: solo l'amministratore può modificarli</summary>
public class AdminEndpointsTests
{
    private static readonly Identity Owner = new("owner-id", "owner@example.com", true);
    private static readonly Identity Guest = new("guest-id", "guest@example.com", true);

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static JsonElement Cards(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void ImportJson_is_forbidden_for_regular_users()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var controller = new CatalogController(db, AuthOn(), null!).WithUser(Guest);

        var result = controller.ImportJson(Cards("""[{"card_set_id":"OP01-001","card_image_id":"OP01-001"}]"""));

        Assert.Equal(403, result.StatusOf());
        Assert.Empty(db.Catalog());
    }

    [Fact]
    public void ImportJson_merges_cards_for_the_owner()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var controller = new CatalogController(db, AuthOn(), null!).WithUser(Owner);

        var result = controller.ImportJson(Cards("""[{"card_set_id":"OP01-001","card_image_id":"OP01-001"},{"card_set_id":"OP01-002","card_image_id":"OP01-002"}]"""));

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(2, db.Catalog().Count);
    }

    [Fact]
    public void ImportJson_ignores_values_that_are_not_card_objects()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var controller = new CatalogController(db, AuthOn(), null!).WithUser(Owner);

        controller.ImportJson(Cards("""[1,"x",{"card_set_id":"OP01-001","card_image_id":"OP01-001"}]"""));

        Assert.Single(db.Catalog());
    }

    [Fact]
    public void Catalog_is_readable_by_any_user()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001" } });
        var controller = new CatalogController(db, AuthOn(), null!).WithUser(Guest);

        var ok = Assert.IsType<OkObjectResult>(controller.Get());

        Assert.Single(Assert.IsType<List<CardRow>>(ok.Value));
    }

    [Fact]
    public async Task Price_sync_is_forbidden_for_regular_users()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var cardTrader = new CardTraderService(db, new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())), TestConfig.Of());
        var controller = new PricesController(db, AuthOn(), cardTrader).WithUser(Guest);

        Assert.Equal(403, (await controller.SyncCardTrader()).StatusOf());
    }

    [Fact]
    public async Task Price_sync_asks_for_the_token_when_it_is_missing()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var cardTrader = new CardTraderService(db, new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())), TestConfig.Of());
        var controller = new PricesController(db, AuthOn(), cardTrader).WithUser(Owner);

        var result = await controller.SyncCardTrader();

        Assert.False(cardTrader.HasToken);
        Assert.Equal(400, result.StatusOf());
    }

    [Fact]
    public void Everything_is_allowed_in_local_mode_without_login()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var authOff = new AuthService(TestConfig.Of(), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        var controller = new CatalogController(db, authOff, null!).WithUser(new Identity(Db.Local, null, true));

        var result = controller.ImportJson(Cards("""[{"card_set_id":"OP01-001","card_image_id":"OP01-001"}]"""));

        Assert.IsType<OkObjectResult>(result);
    }
}

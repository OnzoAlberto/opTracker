using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Middleware;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

/// <summary>chi non ha un account vede il catalogo ma mai i prezzi</summary>
public class GuestDataTests
{
    private static readonly Identity Guest = new(ApiAuthMiddleware.GuestUid, null, false);
    private static readonly Identity User = new("3f2b8c1e-aaaa-bbbb-cccc-123456789012", "a@b.it", true);

    private static AuthService Auth() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static Db NewDb(TempDir dir)
    {
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Zoro", MarketPrice = "2.50" } });
        db.SavePrices(new PricesFile { Currency = "EUR", Prices = new() { ["OP01-001"] = 1.5 } });
        return db;
    }

    private static T Value<T>(IActionResult r) => (T)Assert.IsType<OkObjectResult>(r).Value!;

    [Fact]
    public void Guests_get_the_catalog_without_market_prices()
    {
        using var dir = new TempDir();
        var c = new CatalogController(NewDb(dir), Auth(), null!).WithUser(Guest);

        var card = Assert.Single(Value<List<CardRow>>(c.Get()));

        Assert.Equal("Zoro", card.CardName);
        Assert.Null(card.MarketPrice);
    }

    [Fact]
    public void Guests_get_no_prices_and_the_stored_catalog_is_untouched()
    {
        using var dir = new TempDir();
        var db = NewDb(dir);

        var prices = Value<PricesFile>(new PricesController(db, Auth(), null!).WithUser(Guest).Get());

        Assert.Empty(prices.Prices);
        Assert.Equal("2.50", Assert.Single(db.Catalog()).MarketPrice);
        Assert.Equal(1.5, db.Prices().Prices["OP01-001"]);
    }

    [Fact]
    public void Logged_in_users_keep_prices()
    {
        using var dir = new TempDir();
        var db = NewDb(dir);

        Assert.Equal("2.50", Assert.Single(Value<List<CardRow>>(new CatalogController(db, Auth(), null!).WithUser(User).Get())).MarketPrice);
        Assert.Equal(1.5, Value<PricesFile>(new PricesController(db, Auth(), null!).WithUser(User).Get()).Prices["OP01-001"]);
    }
}

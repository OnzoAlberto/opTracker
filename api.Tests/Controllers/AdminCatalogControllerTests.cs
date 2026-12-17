using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class AdminCatalogControllerTests
{
    private static readonly Identity Owner = new("owner-id", "owner@example.com", true);
    private static readonly Identity Guest = new("guest-id", "guest@example.com", true);

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static AdminCatalogController As(Db db, Identity who) => new AdminCatalogController(db, AuthOn()).WithUser(who);

    private static Dictionary<string, string?> NewCard(string? image = "https://example.com/a.jpg") => new()
    {
        ["card_set_id"] = "ST38-001", ["card_image_id"] = "ST38-001", ["card_name"] = "Nuova", ["card_image"] = image,
    };

    [Fact]
    public void Regular_users_cannot_use_any_endpoint()
    {
        using var dir = new TempDir();
        var c = As(TestConfig.NewDb(dir), Guest);

        Assert.Equal(403, c.List().StatusOf());
        Assert.Equal(403, c.Create(NewCard()).StatusOf());
        Assert.Equal(403, c.Edit("OP01-001", new()).StatusOf());
        Assert.Equal(403, c.Resolve("OP01-001", new ResolveInput { Field = "card_name", Action = "api" }).StatusOf());
        Assert.Equal(403, c.Delete("OP01-001").StatusOf());
    }

    [Fact]
    public void The_owner_creates_a_card_and_a_duplicate_gets_409()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var c = As(db, Owner);

        Assert.IsType<OkObjectResult>(c.Create(NewCard()));
        Assert.Equal(409, c.Create(NewCard()).StatusOf());
        Assert.Single(db.Catalog());
    }

    [Fact]
    public void Create_validates_code_name_and_image_address()
    {
        using var dir = new TempDir();
        var c = As(TestConfig.NewDb(dir), Owner);

        var noName = NewCard(); noName["card_name"] = " ";
        var badId = NewCard(); badId["card_image_id"] = "../x";

        Assert.Equal(400, c.Create(noName).StatusOf());
        Assert.Equal(400, c.Create(badId).StatusOf());
        Assert.Equal(400, c.Create(NewCard("javascript:alert(1)")).StatusOf());
        Assert.Equal(400, c.Create(NewCard("http://example.com/a.jpg")).StatusOf());
    }

    [Fact]
    public void Edit_resolve_and_delete_follow_the_rules()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Zoro" } });
        var c = As(db, Owner);

        Assert.IsType<NoContentResult>(c.Edit("OP01-001", new() { ["card_name"] = "Mio" }));
        Assert.Equal(404, c.Edit("OP99-999", new() { ["card_name"] = "x" }).StatusOf());
        Assert.Equal(400, c.Resolve("OP01-001", new ResolveInput { Field = "card_name", Action = "boh" }).StatusOf());
        Assert.Equal(400, c.Resolve("OP01-001", new ResolveInput { Field = "card_set_id", Action = "api" }).StatusOf());
        Assert.IsType<NoContentResult>(c.Resolve("OP01-001", new ResolveInput { Field = "card_name", Action = "api" }));
        Assert.Equal("Zoro", db.Catalog().Single().CardName);
        Assert.Equal(409, c.Delete("OP01-001").StatusOf());
    }
}

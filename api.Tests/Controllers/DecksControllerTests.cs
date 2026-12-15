using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class DecksControllerTests
{
    private static (DecksController controller, Db db) Create(TempDir dir)
    {
        var db = TestConfig.NewDb(dir);
        var auth = new AuthService(TestConfig.Of(), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        return (new DecksController(db, auth).WithUser(new Identity("u1", null, true)), db);
    }

    [Fact]
    public void Upsert_creates_then_updates_a_deck_using_the_route_id()
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir);

        controller.Upsert("abc-1", new DeckRow { Id = "ignored", Name = "Red", List = "4xOP01-001" });
        controller.Upsert("abc-1", new DeckRow { Name = "Red v2", List = "" });

        var deck = Assert.Single(db.User("u1", false).Decks());
        Assert.Equal("abc-1", deck.Id);
        Assert.Equal("Red v2", deck.Name);
    }

    [Fact]
    public void Upsert_rejects_invalid_ids_and_oversized_content()
    {
        using var dir = new TempDir();
        var (controller, _) = Create(dir);

        Assert.Equal(400, controller.Upsert("bad id", new DeckRow()).StatusOf());
        Assert.Equal(400, controller.Upsert("ok", new DeckRow { Name = new string('a', 121) }).StatusOf());
        Assert.Equal(400, controller.Upsert("ok", new DeckRow { List = new string('a', 20_001) }).StatusOf());
    }

    [Fact]
    public void Upsert_refuses_a_new_deck_beyond_the_limit_but_allows_updating_existing_ones()
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir);
        for (var i = 0; i < 500; i++) db.User("u1", false).UpsertDeck(new DeckRow { Id = "d" + i, Name = "x" });

        Assert.Equal(400, controller.Upsert("new-deck", new DeckRow { Name = "x" }).StatusOf());
        Assert.IsType<NoContentResult>(controller.Upsert("d1", new DeckRow { Name = "renamed" }));
    }

    [Fact]
    public void Delete_removes_the_deck_and_validates_the_id()
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir);
        controller.Upsert("abc", new DeckRow { Name = "x" });

        Assert.Equal(400, controller.Delete("bad id").StatusOf());
        Assert.IsType<NoContentResult>(controller.Delete("abc"));
        Assert.Empty(db.User("u1", false).Decks());
    }
}

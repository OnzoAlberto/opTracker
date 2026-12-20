using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class OpeningsControllerTests
{
    private static readonly Identity User = new("user-1", "u@example.com", false);
    private static readonly Identity Other = new("user-2", "o@example.com", false);

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static OpeningsController As(Db db, Identity who) => new OpeningsController(db, AuthOn()).WithUser(who);

    private static OpeningRow Op(int packs = 24, string date = "2026-12-20") =>
        new() { Date = date, Set = "OP-09", Packs = packs, Spent = 96.5, Note = "box" };

    [Fact]
    public void Saves_lists_newest_first_and_deletes()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var c = As(db, User);

        Assert.IsType<NoContentResult>(c.Upsert("a1", Op(date: "2026-11-01")));
        Assert.IsType<NoContentResult>(c.Upsert("a2", Op(date: "2026-12-01")));
        var list = Assert.IsType<List<OpeningRow>>(Assert.IsType<OkObjectResult>(c.Get()).Value);
        Assert.Equal(new[] { "a2", "a1" }, list.Select(x => x.Id));

        Assert.IsType<NoContentResult>(c.Delete("a2"));
        Assert.Single(Assert.IsType<List<OpeningRow>>(Assert.IsType<OkObjectResult>(c.Get()).Value));
    }

    [Fact]
    public void Each_user_sees_only_their_own_openings()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        As(db, User).Upsert("a1", Op());
        Assert.Empty(Assert.IsType<List<OpeningRow>>(Assert.IsType<OkObjectResult>(As(db, Other).Get()).Value));
    }

    [Theory]
    [InlineData(0, "2026-12-20", "OP-09")]
    [InlineData(1001, "2026-12-20", "OP-09")]
    [InlineData(5, "20/12/2026", "OP-09")]
    [InlineData(5, "2026-12-20", "")]
    public void Rejects_invalid_openings(int packs, string date, string set)
    {
        using var dir = new TempDir();
        var o = Op(packs, date); o.Set = set;
        Assert.IsType<ObjectResult>(As(TestConfig.NewDb(dir), User).Upsert("a1", o));
    }

    [Fact]
    public void Rejects_negative_spend_and_bad_id()
    {
        using var dir = new TempDir();
        var c = As(TestConfig.NewDb(dir), User);
        var o = Op(); o.Spent = -1;
        Assert.IsType<ObjectResult>(c.Upsert("a1", o));
        Assert.IsType<ObjectResult>(c.Upsert("a/b", Op()));
    }
}

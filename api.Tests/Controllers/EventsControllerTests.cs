using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class EventsControllerTests
{
    private static readonly Identity Owner = new("owner-id", "owner@example.com", true);
    private static readonly Identity Guest = new("guest-id", "guest@example.com", true);

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static EventsController As(TempDir dir, Db db, Identity who)
    {
        var f = new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage()));
        var top = new TopService(new FakeHostEnvironment(dir.Path), f, new TopDecksSource(new FakeHostEnvironment(dir.Path), f));
        return new EventsController(db, AuthOn(), top).WithUser(who);
    }

    private static CalendarEvent Ev(string date = "2026-12-24", string title = "OP-15 release", string kind = "set", string url = "") =>
        new() { Date = date, Title = title, Kind = kind, Url = url };

    [Fact]
    public void Regular_users_cannot_change_events()
    {
        using var dir = new TempDir();
        var c = As(dir, TestConfig.NewDb(dir), Guest);

        Assert.Equal(403, c.Create(Ev()).StatusOf());
        Assert.Equal(403, c.Update("abc", Ev()).StatusOf());
        Assert.Equal(403, c.Delete("abc").StatusOf());
    }

    [Fact]
    public void The_owner_creates_updates_and_deletes_events()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var c = As(dir, db, Owner);

        Assert.IsType<OkObjectResult>(c.Create(Ev()));
        var id = db.Events().Single().Id;
        Assert.IsType<NoContentResult>(c.Update(id, Ev("2026-12-31", "Renamed", "tournament", "https://example.com/x")));
        Assert.Equal("Renamed", db.Events().Single().Title);
        Assert.Equal(404, c.Update("missing", Ev()).StatusOf());
        Assert.IsType<NoContentResult>(c.Delete(id));
        Assert.Empty(db.Events());
    }

    [Theory]
    [InlineData("2026-13-45", "x", "set", "")]
    [InlineData("2026-12-24", "", "set", "")]
    [InlineData("2026-12-24", "x", "party", "")]
    [InlineData("2026-12-24", "x", "set", "http://insecure.example")]
    public void Invalid_events_are_rejected(string date, string title, string kind, string url)
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        Assert.Equal(400, As(dir, db, Owner).Create(Ev(date, title, kind, url)).StatusOf());
        Assert.Empty(db.Events());
    }

    [Fact]
    public void Events_are_kept_after_a_restart_in_date_order()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.SaveEvent(Ev("2027-02-01", "B"), out _);
        db.SaveEvent(Ev("2027-01-01", "A"), out _);

        Assert.Equal(new[] { "A", "B" }, TestConfig.NewDb(dir).Events().Select(e => e.Title));
    }

    [Fact]
    public void Import_adds_the_official_releases_once_and_only_for_the_owner()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        Assert.IsType<ObjectResult>(As(dir, db, Guest).Import());
        Assert.Empty(db.Events());

        Assert.IsType<OkObjectResult>(As(dir, db, Owner).Import());
        var n = db.Events().Count;
        Assert.Equal(OpTracker.Api.Services.ReleaseCalendar.Official.Count, n);
        Assert.All(db.Events(), e => Assert.Null(OpTracker.Api.Validation.Check.Event(e)));

        As(dir, db, Owner).Import();
        Assert.Equal(n, db.Events().Count);
    }

    [Fact]
    public void Import_points_each_release_to_its_own_product_page_and_fixes_old_generic_links()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var old = OpTracker.Api.Services.ReleaseCalendar.Official[2];
        db.SaveEvent(new CalendarEvent { Date = old.Date, Title = old.Title, Kind = "set", Url = OpTracker.Api.Services.ReleaseCalendar.Site }, out _);

        As(dir, db, Owner).Import();

        Assert.Equal("https://en.onepiece-cardgame.com/products/eb06.html", db.Events().Single(e => e.Title == old.Title).Url);
        Assert.Contains("https://en.onepiece-cardgame.com/products/op19.html", db.Events().Select(e => e.Url));
        Assert.Contains("https://en.onepiece-cardgame.com/products/st38.html", db.Events().Select(e => e.Url));
    }
}

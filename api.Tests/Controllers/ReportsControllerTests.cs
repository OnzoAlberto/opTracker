using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class ReportsControllerTests
{
    private static readonly Identity Owner = new("owner-id", "owner@example.com", true);
    private static readonly Identity Guest = new("guest", null, false);

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static ReportsController As(Db db, Identity who) => new ReportsController(db, AuthOn()).WithUser(who);

    private static BugReport Rep(string message = "Il grafico non si vede", string kind = "bug") =>
        new() { Kind = kind, Message = message, Page = "/top", Lang = "it", Browser = "Test" };

    [Fact]
    public void Anyone_can_send_a_report_and_it_is_saved_with_id_and_time()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        Assert.IsType<NoContentResult>(As(db, Guest).Send(Rep("  ciao  ")));

        var saved = Assert.Single(TestConfig.NewDb(dir).Reports());
        Assert.Equal("ciao", saved.Message);
        Assert.NotEqual("", saved.Id);
        Assert.EndsWith("Z", saved.At);
    }

    [Theory]
    [InlineData("", "bug")]
    [InlineData("   ", "bug")]
    [InlineData("ok", "spam")]
    public void Invalid_reports_are_rejected(string message, string kind)
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        Assert.Equal(400, As(db, Guest).Send(Rep(message, kind)).StatusOf());
        Assert.Equal(400, As(db, Guest).Send(Rep(new string('x', 2001))).StatusOf());
        Assert.Empty(db.Reports());
    }

    [Fact]
    public void Only_the_owner_reads_and_deletes_reports()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        As(db, Guest).Send(Rep());
        var id = db.Reports().Single().Id;

        Assert.Equal(403, As(db, Guest).List().StatusOf());
        Assert.Equal(403, As(db, Guest).Delete(id).StatusOf());
        Assert.IsType<OkObjectResult>(As(db, Owner).List());
        Assert.IsType<NoContentResult>(As(db, Owner).Delete(id));
        Assert.Equal(404, As(db, Owner).Delete(id).StatusOf());
    }

    [Fact]
    public void Only_the_latest_reports_are_kept()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);

        for (var i = 0; i < Db.MaxReports + 5; i++) db.AddReport(Rep("n" + i));

        Assert.Equal(Db.MaxReports, db.Reports().Count);
    }
}

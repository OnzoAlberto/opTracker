using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class AlertsControllerTests
{
    private static readonly Identity User = new("user-1", "u@example.com", false);
    private static readonly Identity Other = new("user-2", "o@example.com", false);

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static AlertsController As(Db db, Identity who) => new AlertsController(db, AuthOn()).WithUser(who);

    private static Dictionary<string, double> List(AlertsController c) =>
        Assert.IsType<Dictionary<string, double>>(Assert.IsType<OkObjectResult>(c.Get()).Value);

    [Fact]
    public void Sets_updates_and_removes_a_threshold()
    {
        using var dir = new TempDir();
        var c = As(TestConfig.NewDb(dir), User);

        Assert.IsType<NoContentResult>(c.Set("OP01-001", new AlertBody { Price = 2.456 }));
        Assert.Equal(2.46, List(c)["OP01-001"]);
        Assert.IsType<NoContentResult>(c.Set("OP01-001", new AlertBody { Price = 1 }));
        Assert.Equal(1, List(c)["OP01-001"]);
        Assert.IsType<NoContentResult>(c.Set("OP01-001", new AlertBody { Price = 0 }));
        Assert.Empty(List(c));
    }

    [Fact]
    public void Each_user_has_their_own_thresholds_and_they_survive_a_restart()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        As(db, User).Set("OP01-001", new AlertBody { Price = 3 });

        Assert.Empty(List(As(db, Other)));
        Assert.Single(List(As(TestConfig.NewDb(dir), User)));
    }

    [Theory]
    [InlineData("../x", 1)]
    [InlineData("OP01-001", -1)]
    [InlineData("OP01-001", double.NaN)]
    [InlineData("OP01-001", 2000000)]
    public void Rejects_invalid_input(string id, double price)
    {
        using var dir = new TempDir();
        Assert.Equal(400, As(TestConfig.NewDb(dir), User).Set(id, new AlertBody { Price = price }).StatusOf());
    }
}

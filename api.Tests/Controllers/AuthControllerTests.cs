using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class AuthControllerTests
{
    private static AuthController Create(TempDir dir, Identity who, params (string, string?)[] config)
    {
        var auth = new AuthService(TestConfig.Of(config), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        return new AuthController(TestConfig.NewDb(dir), auth).WithUser(who);
    }

    private static JsonElement Json(IActionResult r) =>
        JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(r).Value);

    [Fact]
    public void Config_exposes_only_the_public_settings()
    {
        using var dir = new TempDir();
        var c = Create(dir, new Identity("x", null, false),
            ("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "anon"), ("Security:OwnerEmail", "secret@owner.it"));

        var json = Json(c.Config());

        Assert.True(json.GetProperty("enabled").GetBoolean());
        Assert.Equal("anon", json.GetProperty("anonKey").GetString());
        Assert.DoesNotContain("secret@owner.it", json.ToString());
    }

    [Fact]
    public void Me_reports_the_email_and_whether_the_user_is_the_owner()
    {
        using var dir = new TempDir();
        var c = Create(dir, new Identity("id", "owner@example.com", true),
            ("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com"));

        var json = Json(c.MeInfo());

        Assert.Equal("owner@example.com", json.GetProperty("email").GetString());
        Assert.True(json.GetProperty("owner").GetBoolean());
        Assert.True(json.GetProperty("authEnabled").GetBoolean());
    }
}

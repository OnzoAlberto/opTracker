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
    public void Config_exposes_the_captcha_site_key_only_when_configured()
    {
        using var dir = new TempDir();
        var login = new[] { ("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "anon") };
        var off = Create(dir, new Identity("x", null, false), login);
        var on = Create(dir, new Identity("x", null, false), login.Append(("Security:TurnstileSiteKey", " 0x4AAA ")).ToArray());

        Assert.Equal("", Json(off.Config()).GetProperty("captchaSiteKey").GetString());
        Assert.Equal("0x4AAA", Json(on.Config()).GetProperty("captchaSiteKey").GetString());
    }

    private const string Uid = "3f2b8c1e-aaaa-bbbb-cccc-123456789012";
    private static readonly (string, string?)[] Login = { ("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com") };

    [Fact]
    public async Task DeleteMe_erases_the_data_and_removes_the_supabase_user_when_a_service_key_is_set()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.User(Uid, false).SetQty("A", 1);
        var auth = new AuthService(TestConfig.Of(Login.Append(("Supabase:ServiceRoleKey", "service")).ToArray()), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        var c = new AuthController(db, auth).WithUser(new Identity(Uid, "user@example.com", true));

        var json = Json(await c.DeleteMe(CancellationToken.None));

        Assert.True(json.GetProperty("dataDeleted").GetBoolean());
        Assert.True(json.GetProperty("accountDeleted").GetBoolean());
        Assert.Empty(db.User(Uid, false).Collection());
    }

    [Fact]
    public async Task DeleteMe_still_erases_the_data_without_a_service_key()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        db.User(Uid, false).SetQty("A", 1);
        var auth = new AuthService(TestConfig.Of(Login), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        var c = new AuthController(db, auth).WithUser(new Identity(Uid, "user@example.com", true));

        var json = Json(await c.DeleteMe(CancellationToken.None));

        Assert.True(json.GetProperty("dataDeleted").GetBoolean());
        Assert.False(json.GetProperty("accountDeleted").GetBoolean());
        Assert.Empty(db.User(Uid, false).Collection());
    }

    [Fact]
    public async Task DeleteMe_is_refused_for_the_administrator()
    {
        using var dir = new TempDir();
        var c = Create(dir, new Identity(Uid, "owner@example.com", true), Login);

        Assert.Equal(403, (await c.DeleteMe(CancellationToken.None)).StatusOf());
    }

    [Fact]
    public async Task DeleteMe_is_refused_in_local_mode()
    {
        using var dir = new TempDir();
        var c = Create(dir, new Identity("local", null, true));

        Assert.Equal(400, (await c.DeleteMe(CancellationToken.None)).StatusOf());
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

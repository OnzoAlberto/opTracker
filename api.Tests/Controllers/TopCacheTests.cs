using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class TopCacheTests
{
    private static readonly Identity Owner = new("owner-id", "owner@example.com", true);
    private static readonly Identity Guest = new("guest-id", "guest@example.com", true);
    private const string Tournaments = """[{"set_group":"OP13","start_date":"2026-12-01","tournament_results":[],"leader_breakdown":[{"deck_type":"OP13-001","count":5}]}]""";

    private static AuthService AuthOn() => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
        new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    private static TopService Top(TempDir dir, Db db, StubHandler h)
    {
        var f = new StubHttpClientFactory(h);
        var env = new FakeHostEnvironment(dir.Path);
        return new TopService(env, f, new TopDecksSource(env, f), db);
    }

    private static AdminTopCacheController Admin(Db db, TopService top, Identity who, string body)
    {
        var c = new AdminTopCacheController(db, AuthOn(), top).WithUser(who);
        c.ControllerContext.HttpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return c;
    }

    [Fact]
    public async Task Uploaded_copy_is_used_when_Egman_answers_403_and_survives_a_new_service()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var blocked = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        Assert.IsType<OkObjectResult>(await Admin(db, Top(dir, db, blocked), Owner, Tournaments).Put(default));

        var restarted = Top(dir, db, blocked); // come dopo un deploy: nuovo servizio, stesso database
        var (data, err) = await restarted.MetaAsync("", null, true);
        Assert.NotNull(data);
        Assert.Equal("", err);
    }

    [Fact]
    public async Task Without_any_copy_a_403_is_reported()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var (data, err) = await Top(dir, db, new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden))).MetaAsync("", null, false);
        Assert.Null(data);
        Assert.Contains("403", err);
    }

    [Fact]
    public async Task The_request_to_Egman_looks_like_a_browser()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        HttpRequestMessage? egman = null;
        var h = new StubHandler(r => { if (r.RequestUri!.Host.Contains("egmanevents")) egman = r; return StubHandler.Json(Tournaments); });
        await Top(dir, db, h).MetaAsync("", null, false);
        Assert.Contains("Mozilla/5.0", egman!.Headers.UserAgent.ToString());
        Assert.Equal("https://deckbuilder.egmanevents.com/", egman.Headers.Referrer?.ToString());
    }

    [Fact]
    public async Task A_fresh_copy_is_not_downloaded_again()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var egman = 0;
        var h = new StubHandler(r => { if (r.RequestUri!.Host.Contains("egmanevents")) egman++; return StubHandler.Json(Tournaments); });
        await Top(dir, db, h).MetaAsync("", null, false);
        await Top(dir, db, h).MetaAsync("", null, false);
        Assert.Equal(1, egman);
    }

    [Fact]
    public async Task Meta_reports_zero_decklists_for_a_leader_without_lists()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        const string egmanJson = """[{"set_group":"OP13","start_date":"2026-12-01","tournament_name":"T","player_count":50,"leader_breakdown":[{"deck_type":"OP13-001","count":5},{"deck_type":"OP13-002","count":4}],"top_cut_breakdown":[],"tournament_results":[{"deck_type":"OP13-001","placement":1,"player_name":"Ann","decklist":{"OP01-010":4}}]}]""";
        var h = new StubHandler(r => StubHandler.Json(egmanJson));
        var (data, _) = await Top(dir, db, h).MetaAsync("", null, false);
        var rows = System.Text.Json.JsonSerializer.SerializeToElement(data!).GetProperty("rows");
        int Decks(string code) => rows.EnumerateArray().First(x => x.GetProperty("code").GetString() == code).GetProperty("decks").GetInt32();
        Assert.Equal(0, Decks("OP13-002")); // nessuna lista: non deve comparire nella tier list
    }

    [Fact]
    public async Task Only_the_owner_can_upload_and_the_file_is_validated()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var top = Top(dir, db, new StubHandler(_ => new HttpResponseMessage()));
        Assert.Equal(403, (await Admin(db, top, Guest, Tournaments).Put(default)).StatusOf());
        Assert.Equal(400, (await Admin(db, top, Owner, "not json").Put(default)).StatusOf());
        Assert.Equal(400, (await Admin(db, top, Owner, "[]").Put(default)).StatusOf());
        Assert.Equal(400, (await Admin(db, top, Owner, """[{"x":1}]""").Put(default)).StatusOf());
    }

    [Fact]
    public async Task Startup_warmup_downloads_once_and_keeps_the_old_copy_if_Egman_fails()
    {
        using var dir = new TempDir();
        var db = TestConfig.NewDb(dir);
        var egman = 0;
        var ok = new StubHandler(r => { if (r.RequestUri!.Host.Contains("egmanevents")) egman++; return StubHandler.Json(Tournaments); });
        Assert.True(await Top(dir, db, ok).WarmAsync());
        Assert.Equal(1, egman);

        var blocked = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        Assert.True(await Top(dir, db, blocked).WarmAsync()); // c'è la copia del giorno prima
        Assert.True(blocked.Calls >= 1);

        using var empty = new TempDir();
        Assert.False(await Top(empty, TestConfig.NewDb(empty), blocked).WarmAsync());
    }
}

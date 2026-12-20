using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OpTracker.Api.Extensions;
using OpTracker.Api.Middleware;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Middleware;

public class ApiAuthMiddlewareTests
{
    private const string Token = "token-0123456789-0123456789";
    private const string Uid = "3f2b8c1e-aaaa-bbbb-cccc-123456789012";

    private static readonly IServiceProvider Services = new ServiceCollection().AddLogging().BuildServiceProvider();

    private static DefaultHttpContext Context(string path, string? bearer = null, string method = "GET", string query = "")
    {
        var ctx = new DefaultHttpContext { RequestServices = Services };
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        ctx.Request.QueryString = new QueryString(query);
        ctx.Response.Body = new MemoryStream();
        if (bearer != null) ctx.Request.Headers.Authorization = "Bearer " + bearer;
        return ctx;
    }

    private static AuthService AuthOn(StubHandler handler) => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k")),
        new StubHttpClientFactory(handler));

    private static AuthService AuthOff() =>
        new(TestConfig.Of(), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

    [Theory]
    [InlineData("POST", "/api/reports", true)]
    [InlineData("GET", "/api/reports", false)]
    [InlineData("DELETE", "/api/reports", false)]
    [InlineData("POST", "/api/decks", false)]
    public void Only_sending_a_report_is_a_public_write(string method, string path, bool expected)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = method;
        ctx.Request.Path = path;

        Assert.Equal(expected, ApiAuthMiddleware.IsPublicWrite(ctx.Request));
    }

    [Fact]
    public async Task Without_login_the_request_runs_as_the_local_user()
    {
        var called = false;
        var mw = new ApiAuthMiddleware(_ => { called = true; return Task.CompletedTask; }, AuthOff());
        var ctx = Context("/api/collection");

        await mw.InvokeAsync(ctx);

        Assert.True(called);
        Assert.Equal(Db.Local, ctx.Who().Uid);
    }

    [Fact]
    public async Task Hosted_without_login_configured_stays_closed_instead_of_falling_back_to_local_mode()
    {
        var called = false;
        var auth = new AuthService(TestConfig.Of(("Security:BehindProxy", "true")), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        var mw = new ApiAuthMiddleware(_ => { called = true; return Task.CompletedTask; }, auth);
        var ctx = Context("/api/collection");

        await mw.InvokeAsync(ctx);

        Assert.False(called);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, ctx.Response.StatusCode);
    }

    [Fact]
    public void Costly_paths_are_the_catalog_and_the_set_pages_but_not_the_catalog_import()
    {
        Assert.True(ServiceCollectionExtensions.IsCostly("/api/catalog"));
        Assert.True(ServiceCollectionExtensions.IsCostly("/sets/op18"));
        Assert.True(ServiceCollectionExtensions.IsCostly("/sitemap-sets.xml"));
        Assert.True(ServiceCollectionExtensions.IsCostly("/cards/op01-001"));
        Assert.True(ServiceCollectionExtensions.IsCostly("/leaders"));
        Assert.True(ServiceCollectionExtensions.IsCostly("/sitemap-cards.xml"));
        Assert.False(ServiceCollectionExtensions.IsCostly("/api/catalog/import"));
        Assert.False(ServiceCollectionExtensions.IsCostly("/api/decks"));
    }

    [Fact]
    public async Task Missing_token_gets_401_and_the_pipeline_stops()
    {
        var called = false;
        var mw = new ApiAuthMiddleware(_ => { called = true; return Task.CompletedTask; }, AuthOn(new StubHandler(_ => new HttpResponseMessage())));
        var ctx = Context("/api/collection");

        await mw.InvokeAsync(ctx);

        Assert.False(called);
        Assert.Equal((int)HttpStatusCode.Unauthorized, ctx.Response.StatusCode);
    }

    [Fact]
    public async Task Invalid_token_gets_401()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}", HttpStatusCode.Unauthorized));
        var mw = new ApiAuthMiddleware(_ => Task.CompletedTask, AuthOn(handler));
        var ctx = Context("/api/collection", Token);

        await mw.InvokeAsync(ctx);

        Assert.Equal((int)HttpStatusCode.Unauthorized, ctx.Response.StatusCode);
    }

    [Fact]
    public async Task Valid_token_sets_the_identity_and_continues()
    {
        var handler = new StubHandler(_ => StubHandler.Json($"{{\"id\":\"{Uid}\",\"email\":\"a@b.it\"}}"));
        var called = false;
        var mw = new ApiAuthMiddleware(_ => { called = true; return Task.CompletedTask; }, AuthOn(handler));
        var ctx = Context("/api/collection", Token);

        await mw.InvokeAsync(ctx);

        Assert.True(called);
        Assert.Equal(Uid, ctx.Who().Uid);
    }

    [Theory]
    [InlineData("/api/auth/config")]
    [InlineData("/index.html")]
    [InlineData("/")]
    public async Task Public_paths_do_not_require_a_token(string path)
    {
        var called = false;
        var mw = new ApiAuthMiddleware(_ => { called = true; return Task.CompletedTask; }, AuthOn(new StubHandler(_ => new HttpResponseMessage())));

        await mw.InvokeAsync(Context(path));

        Assert.True(called);
    }

    [Theory]
    [InlineData("/api/catalog")]
    [InlineData("/api/meta")]
    [InlineData("/api/top/meta")]
    [InlineData("/api/top/decks")]
    [InlineData("/api/top/card")]
    public async Task Guests_can_read_the_shared_data_without_a_token(string path)
    {
        var called = false;
        var mw = new ApiAuthMiddleware(_ => { called = true; return Task.CompletedTask; }, AuthOn(new StubHandler(_ => new HttpResponseMessage())));
        var ctx = Context(path);

        await mw.InvokeAsync(ctx);

        Assert.True(called);
        Assert.Equal(ApiAuthMiddleware.GuestUid, ctx.Who().Uid);
    }

    [Fact]
    public async Task An_expired_token_on_a_shared_read_still_works_as_guest()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}", HttpStatusCode.Unauthorized));
        var ctx = Context("/api/catalog", Token);

        await new ApiAuthMiddleware(_ => Task.CompletedTask, AuthOn(handler)).InvokeAsync(ctx);

        Assert.Equal(ApiAuthMiddleware.GuestUid, ctx.Who().Uid);
    }

    [Theory]
    [InlineData("/api/collection", "GET", "")]
    [InlineData("/api/wishlist", "GET", "")]
    [InlineData("/api/decks", "GET", "")]
    [InlineData("/api/me", "GET", "")]
    [InlineData("/api/prices", "GET", "")]
    [InlineData("/api/catalog/import", "POST", "")]
    [InlineData("/api/prices/cardtrader", "POST", "")]
    [InlineData("/api/catalog", "POST", "")]
    [InlineData("/api/catalog", "DELETE", "")]
    [InlineData("/api/top/meta", "GET", "?set=OP01&refresh=1")]
    public async Task Guests_cannot_touch_personal_data_write_or_force_a_refresh(string path, string method, string query)
    {
        var called = false;
        var mw = new ApiAuthMiddleware(_ => { called = true; return Task.CompletedTask; }, AuthOn(new StubHandler(_ => new HttpResponseMessage())));
        var ctx = Context(path, null, method, query);

        await mw.InvokeAsync(ctx);

        Assert.False(called);
        Assert.Equal((int)HttpStatusCode.Unauthorized, ctx.Response.StatusCode);
    }
}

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

    private static DefaultHttpContext Context(string path, string? bearer = null)
    {
        var ctx = new DefaultHttpContext { RequestServices = Services };
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        if (bearer != null) ctx.Request.Headers.Authorization = "Bearer " + bearer;
        return ctx;
    }

    private static AuthService AuthOn(StubHandler handler) => new(
        TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k")),
        new StubHttpClientFactory(handler));

    private static AuthService AuthOff() =>
        new(TestConfig.Of(), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));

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
}

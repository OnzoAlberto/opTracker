using Microsoft.AspNetCore.Http;
using OpTracker.Api.Middleware;
using Xunit;

namespace OpTracker.Api.Tests.Middleware;

public class SecurityHeadersMiddlewareTests
{
    private static async Task<DefaultHttpContext> Run(string path, bool https = false)
    {
        var mw = new SecurityHeadersMiddleware(_ => Task.CompletedTask);
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = path;
        ctx.Request.IsHttps = https;
        await mw.InvokeAsync(ctx);
        return ctx;
    }

    [Fact]
    public async Task Api_responses_get_the_strict_policy_and_no_cache()
    {
        var ctx = await Run("/api/collection");

        Assert.Equal("nosniff", ctx.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", ctx.Response.Headers["X-Frame-Options"].ToString());
        Assert.Equal("no-store", ctx.Response.Headers["Cache-Control"].ToString());
        Assert.Equal(SecurityHeadersMiddleware.ApiPolicy, ctx.Response.Headers["Content-Security-Policy"].ToString());
    }

    [Fact]
    public async Task Frontend_responses_allow_only_own_and_cloudflare_analytics_scripts_and_do_not_force_no_store()
    {
        var ctx = await Run("/index.html");

        var csp = ctx.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("script-src 'self' https://static.cloudflareinsights.com https://challenges.cloudflare.com https://pagead2.googlesyndication.com", csp);
        Assert.Contains("frame-src https://challenges.cloudflare.com https://googleads.g.doubleclick.net", csp);
        Assert.Contains("https://cloudflareinsights.com https://pagead2.googlesyndication.com", csp);
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Contains("'wasm-unsafe-eval'", csp);
        Assert.Contains("worker-src 'self'", csp);
        Assert.Contains("camera=(self)", ctx.Response.Headers["Permissions-Policy"].ToString());
        Assert.False(ctx.Response.Headers.ContainsKey("Cache-Control"));
    }

    [Fact]
    public async Task Hsts_is_sent_only_over_https()
    {
        Assert.False((await Run("/api/x")).Response.Headers.ContainsKey("Strict-Transport-Security"));
        Assert.True((await Run("/api/x", https: true)).Response.Headers.ContainsKey("Strict-Transport-Security"));
    }
}

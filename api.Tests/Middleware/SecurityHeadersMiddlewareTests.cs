using Microsoft.AspNetCore.Http;
using OpTracker.Api.Middleware;
using Xunit;

namespace OpTracker.Api.Tests.Middleware;

public class SecurityHeadersMiddlewareTests
{
    [Fact]
    public async Task Adds_the_security_headers_and_calls_the_next_middleware()
    {
        var called = false;
        var mw = new SecurityHeadersMiddleware(_ => { called = true; return Task.CompletedTask; });
        var ctx = new DefaultHttpContext();

        await mw.InvokeAsync(ctx);

        Assert.True(called);
        Assert.Equal("nosniff", ctx.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", ctx.Response.Headers["X-Frame-Options"].ToString());
        Assert.Equal("no-store", ctx.Response.Headers["Cache-Control"].ToString());
        Assert.Contains("default-src 'none'", ctx.Response.Headers["Content-Security-Policy"].ToString());
    }
}

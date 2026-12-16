using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class PagesControllerTests
{
    private static PagesController Create(TempDir dir)
    {
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Zoro", SetName = "Romance Dawn" } });
        var ctx = new DefaultHttpContext();
        ctx.Request.Scheme = "https";
        ctx.Request.Host = new HostString("example.onrender.com");
        return new PagesController(db) { ControllerContext = new ControllerContext { HttpContext = ctx } };
    }

    [Fact]
    public void Known_set_returns_html_with_the_absolute_canonical()
    {
        using var dir = new TempDir();

        var r = Assert.IsType<ContentResult>(Create(dir).Set("OP01"));

        Assert.Equal(200, r.StatusCode);
        Assert.StartsWith("text/html", r.ContentType);
        Assert.Contains("https://example.onrender.com/sets/op01", r.Content);
        Assert.Contains("Zoro", r.Content);
    }

    [Fact]
    public void Set_lookup_ignores_case_and_unknown_sets_are_404()
    {
        using var dir = new TempDir();
        var c = Create(dir);

        Assert.Equal(200, Assert.IsType<ContentResult>(c.Set("op01")).StatusCode);
        Assert.Equal(404, Assert.IsType<ContentResult>(c.Set("zz99")).StatusCode);
    }

    [Fact]
    public void Index_and_sitemap_use_the_request_host()
    {
        using var dir = new TempDir();
        var c = Create(dir);

        Assert.Contains("https://example.onrender.com/sets", Assert.IsType<ContentResult>(c.Index()).Content);
        Assert.Contains("<loc>https://example.onrender.com/sets/op01</loc>", Assert.IsType<ContentResult>(c.Sitemap()).Content);
    }
}

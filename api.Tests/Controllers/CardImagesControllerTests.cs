using System.Net;
using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class CardImagesControllerTests
{
    private static readonly Identity User = new("user-1", "u@example.com", false);
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 };

    private static HttpResponseMessage ImageReply(string type = "image/png", byte[]? bytes = null)
    {
        var r = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes ?? Png) };
        r.Content.Headers.ContentType = new(type);
        return r;
    }

    private static (CardImagesController c, StubHandler h) Setup(TempDir dir, Func<HttpRequestMessage, HttpResponseMessage> reply, string imageUrl = "https://optcgapi.com/media/x/OP01-001.jpg", Identity? who = null)
    {
        var db = TestConfig.NewDb(dir);
        db.Merge(new[] { new CardRow { CardSetId = "OP01-001", CardImageId = "OP01-001", CardName = "Zoro", CardImage = imageUrl } });
        var h = new StubHandler(reply);
        var auth = new AuthService(
            TestConfig.Of(("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"), ("Security:OwnerEmail", "owner@example.com")),
            new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        var c = new CardImagesController(db, auth, new StubHttpClientFactory(h), TestConfig.Of()).WithUser(who ?? User);
        return (c, h);
    }

    [Fact]
    public async Task Serves_the_image_of_a_known_card_with_cache_headers()
    {
        using var dir = new TempDir();
        var (c, h) = Setup(dir, _ => ImageReply());
        var file = Assert.IsType<FileContentResult>(await c.Get("OP01-001", default));
        Assert.Equal("image/png", file.ContentType);
        Assert.Equal(Png, file.FileContents);
        Assert.Contains("max-age", c.Response.Headers.CacheControl.ToString());
        Assert.Equal(1, h.Calls);
    }

    [Fact]
    public async Task Unknown_card_is_404_and_nothing_is_fetched()
    {
        using var dir = new TempDir();
        var (c, h) = Setup(dir, _ => ImageReply());
        Assert.IsType<NotFoundResult>(await c.Get("OP99-999", default));
        Assert.Equal(0, h.Calls);
    }

    [Theory]
    [InlineData("http://optcgapi.com/a.jpg")]
    [InlineData("https://evil.example.com/a.jpg")]
    [InlineData("https://optcgapi.com.evil.com/a.jpg")]
    [InlineData("https://127.0.0.1/a.jpg")]
    [InlineData("https://optcgapi.com:8443/a.jpg")]
    public async Task Refuses_hosts_that_are_not_on_the_list_without_fetching(string url)
    {
        using var dir = new TempDir();
        var (c, h) = Setup(dir, _ => ImageReply(), url);
        Assert.Equal(403, (await c.Get("OP01-001", default)).StatusOf());
        Assert.Equal(0, h.Calls);
    }

    [Fact]
    public async Task Refuses_responses_that_are_not_images_or_too_large()
    {
        using var dir = new TempDir();
        Assert.Equal(502, (await Setup(dir, _ => ImageReply("text/html")).c.Get("OP01-001", default)).StatusOf());
        using var dir2 = new TempDir();
        Assert.Equal(502, (await Setup(dir2, _ => ImageReply(bytes: new byte[CardImagesController.MaxBytes + 1])).c.Get("OP01-001", default)).StatusOf());
    }

    [Fact]
    public async Task Guests_cannot_use_it_and_ids_are_validated()
    {
        using var dir = new TempDir();
        var guest = new Identity(OpTracker.Api.Middleware.ApiAuthMiddleware.GuestUid, null, false);
        Assert.Equal(401, (await Setup(dir, _ => ImageReply(), who: guest).c.Get("OP01-001", default)).StatusOf());
        using var dir2 = new TempDir();
        Assert.Equal(400, (await Setup(dir2, _ => ImageReply()).c.Get("../x", default)).StatusOf());
    }
}

using System.Net;
using OpTracker.Api.Models;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Services;

public class AuthServiceTests
{
    private const string Token = "token-0123456789-0123456789";
    private const string Uid = "3f2b8c1e-aaaa-bbbb-cccc-123456789012";

    private static AuthService Create(StubHandler? handler = null, params (string, string?)[] config) =>
        new(TestConfig.Of(config), new StubHttpClientFactory(handler ?? new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))));

    private static readonly (string, string?)[] Enabled =
    {
        ("Supabase:Url", "https://project.supabase.co/"),
        ("Supabase:AnonKey", "anon"),
        ("Security:OwnerEmail", "Owner@Example.com"),
    };

    [Fact]
    public void Is_disabled_without_supabase_settings()
    {
        var auth = Create();

        Assert.False(auth.Enabled);
        Assert.True(auth.IsOwner(new Identity("x", null, false)));
    }

    [Fact]
    public void Is_enabled_with_url_and_key_and_trims_the_trailing_slash()
    {
        var auth = Create(null, Enabled);

        Assert.True(auth.Enabled);
        Assert.Equal("https://project.supabase.co", auth.Url);
        Assert.Equal("anon", auth.AnonKey);
    }

    [Fact]
    public void Accepts_http_only_for_localhost()
    {
        Assert.True(Create(null, ("Supabase:Url", "http://localhost:9999"), ("Supabase:AnonKey", "k")).Enabled);
        Assert.Throws<InvalidOperationException>(() => Create(null, ("Supabase:Url", "http://example.com"), ("Supabase:AnonKey", "k")));
    }

    [Fact]
    public void Owner_must_have_a_confirmed_email_matching_the_configured_one()
    {
        var auth = Create(null, Enabled);

        Assert.True(auth.IsOwner(new Identity(Uid, "owner@example.com", true)));
        Assert.False(auth.IsOwner(new Identity(Uid, "owner@example.com", false)));
        Assert.False(auth.IsOwner(new Identity(Uid, "someone@else.com", true)));
    }

    [Fact]
    public void Nobody_is_owner_when_no_owner_email_is_configured()
    {
        var auth = Create(null, ("Supabase:Url", "https://p.supabase.co"), ("Supabase:AnonKey", "k"));

        Assert.False(auth.IsOwner(new Identity(Uid, "owner@example.com", true)));
    }

    [Theory]
    [InlineData("short")]
    [InlineData("")]
    public async Task Validate_rejects_malformed_tokens_without_calling_supabase(string token)
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}"));
        var auth = Create(handler, Enabled);

        Assert.Null(await auth.Validate(token, CancellationToken.None));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Validate_returns_the_identity_and_caches_it()
    {
        var handler = new StubHandler(_ => StubHandler.Json($"{{\"id\":\"{Uid}\",\"email\":\"a@b.it\",\"email_confirmed_at\":\"2026-01-01T00:00:00Z\"}}"));
        var auth = Create(handler, Enabled);

        var first = await auth.Validate(Token, CancellationToken.None);
        var second = await auth.Validate(Token, CancellationToken.None);

        Assert.Equal(new Identity(Uid, "a@b.it", true), first);
        Assert.Equal(first, second);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Validate_sends_the_api_key_and_the_bearer_token()
    {
        var handler = new StubHandler(_ => StubHandler.Json($"{{\"id\":\"{Uid}\"}}"));
        var auth = Create(handler, Enabled);

        await auth.Validate(Token, CancellationToken.None);

        Assert.Equal("https://project.supabase.co/auth/v1/user", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("anon", handler.LastRequest.Headers.GetValues("apikey").Single());
        Assert.Equal("Bearer " + Token, handler.LastRequest.Headers.GetValues("Authorization").Single());
    }

    [Fact]
    public async Task Validate_marks_unconfirmed_emails()
    {
        var handler = new StubHandler(_ => StubHandler.Json($"{{\"id\":\"{Uid}\",\"email\":\"a@b.it\"}}"));

        var id = await Create(handler, Enabled).Validate(Token, CancellationToken.None);

        Assert.False(id!.EmailConfirmed);
    }

    [Fact]
    public async Task Validate_returns_null_when_supabase_rejects_the_token()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}", HttpStatusCode.Unauthorized));

        Assert.Null(await Create(handler, Enabled).Validate(Token, CancellationToken.None));
    }

    [Fact]
    public async Task Validate_returns_null_for_an_unexpected_user_id()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{\"id\":\"../../etc\"}"));

        Assert.Null(await Create(handler, Enabled).Validate(Token, CancellationToken.None));
    }

    [Fact]
    public async Task Forget_drops_the_cached_tokens_of_that_user()
    {
        var handler = new StubHandler(_ => StubHandler.Json($"{{\"id\":\"{Uid}\"}}"));
        var auth = Create(handler, Enabled);
        await auth.Validate(Token, CancellationToken.None);

        auth.Forget(Uid);
        await auth.Validate(Token, CancellationToken.None);

        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task DeleteUser_calls_the_admin_endpoint_with_the_service_key()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}"));
        var auth = Create(handler, Enabled.Append(("Supabase:ServiceRoleKey", "service")).ToArray());

        Assert.True(await auth.DeleteUser(Uid, CancellationToken.None));

        Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
        Assert.Equal("https://project.supabase.co/auth/v1/admin/users/" + Uid, handler.LastRequest.RequestUri!.ToString());
        Assert.Equal("Bearer service", handler.LastRequest.Headers.GetValues("Authorization").Single());
    }

    [Fact]
    public async Task DeleteUser_does_nothing_without_the_service_key()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}"));

        Assert.False(await Create(handler, Enabled).DeleteUser(Uid, CancellationToken.None));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task DeleteUser_returns_false_when_supabase_refuses_or_is_down()
    {
        var key = Enabled.Append(("Supabase:ServiceRoleKey", "service")).ToArray();

        Assert.False(await Create(new StubHandler(_ => StubHandler.Json("{}", HttpStatusCode.Forbidden)), key).DeleteUser(Uid, CancellationToken.None));
        Assert.False(await Create(new StubHandler(_ => throw new HttpRequestException("down")), key).DeleteUser(Uid, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteUser_rejects_an_unexpected_user_id()
    {
        var handler = new StubHandler(_ => StubHandler.Json("{}"));
        var auth = Create(handler, Enabled.Append(("Supabase:ServiceRoleKey", "service")).ToArray());

        Assert.False(await auth.DeleteUser("../users", CancellationToken.None));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Validate_returns_null_when_the_network_fails()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("down"));

        Assert.Null(await Create(handler, Enabled).Validate(Token, CancellationToken.None));
    }
}

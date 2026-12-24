using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FlowDesk.API.Auth;
using FlowDesk.Application.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.IntegrationTests;

public sealed class AuthEndpointTests(ApiFixture api)
{
    private const string CookieName = "flowdesk_refresh";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_signs_in_and_sets_a_protected_refresh_cookie()
    {
        var response = await RegisterRawAsync(api.NewClient(), ApiFixture.NewEmail());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cookie = SetCookie(response).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);

        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(CookieValue(response), body);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Email_is_unique_regardless_of_case()
    {
        var client = api.NewClient();
        var email = ApiFixture.NewEmail();
        await ApiFixture.RegisterAsync(client, email);

        var response = await RegisterRawAsync(client, email.ToUpperInvariant());

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "email_taken");
    }

    [Fact]
    public async Task Concurrent_registrations_create_one_account()
    {
        var client = api.NewClient(handleCookies: false);
        var email = ApiFixture.NewEmail();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RegisterRawAsync(client, email)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Invalid_registration_returns_errors_per_field()
    {
        var response = await api.NewClient().PostAsJsonAsync(
            "/api/auth/register", new { email = "nope", password = "short" }, Ct);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        var fields = problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order();
        Assert.Equal(["email", "fullName", "password"], fields);
    }

    [Fact]
    public async Task Malformed_json_returns_400()
    {
        var response = await api.NewClient().PostAsync(
            "/api/auth/login", new StringContent("{ nope", Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_works_and_its_token_opens_the_profile()
    {
        var email = ApiFixture.NewEmail();
        await ApiFixture.RegisterAsync(api.NewClient(), email);
        var client = api.NewClient();

        var login = await LoginAsync(client, email, ApiFixture.Password);
        var session = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

        Assert.Equal(email, (await client.GetFromJsonAsync<UserDto>("/api/me", Ct))!.Email);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_account_are_indistinguishable()
    {
        var client = api.NewClient();
        var email = ApiFixture.NewEmail();
        await ApiFixture.RegisterAsync(client, email);

        var wrong = await AssertProblemAsync(
            await LoginAsync(client, email, "wrong-password"), HttpStatusCode.Unauthorized, "invalid_credentials");
        var unknown = await AssertProblemAsync(
            await LoginAsync(client, ApiFixture.NewEmail(), "wrong-password"),
            HttpStatusCode.Unauthorized, "invalid_credentials");

        Assert.Equal(wrong.GetProperty("detail").GetString(), unknown.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Repeated_failures_block_the_account_but_not_others()
    {
        var client = api.NewClient();
        var (victim, other) = (ApiFixture.NewEmail(), ApiFixture.NewEmail());
        await ApiFixture.RegisterAsync(client, victim);
        await ApiFixture.RegisterAsync(client, other);

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, victim, "wrong-password")).StatusCode);

        // Even the right password is refused now; otherwise guessing could simply continue.
        var blocked = await LoginAsync(client, victim, ApiFixture.Password);
        await AssertProblemAsync(blocked, HttpStatusCode.TooManyRequests, "too_many_attempts");
        Assert.InRange(blocked.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 900);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, other, ApiFixture.Password)).StatusCode);
    }

    [Fact]
    public async Task Successful_login_resets_the_failure_count()
    {
        var client = api.NewClient();
        var email = ApiFixture.NewEmail();
        await ApiFixture.RegisterAsync(client, email);

        for (var round = 0; round < 2; round++)
        {
            for (var i = 0; i < 4; i++)
                await LoginAsync(client, email, "wrong-password");
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, email, ApiFixture.Password)).StatusCode);
        }
    }

    [Fact]
    public async Task Credential_endpoints_are_rate_limited_per_address()
    {
        await using var limited = api.WithWebHostBuilder(b => b.UseSetting("RateLimiting:CredentialsPerMinute", "3"));
        var client = limited.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await LoginAsync(client, ApiFixture.NewEmail(), "wrong-password")).StatusCode);

        var response = await LoginAsync(client, ApiFixture.NewEmail(), "wrong-password");
        await AssertProblemAsync(response, HttpStatusCode.TooManyRequests, "rate_limited");
        Assert.NotNull(response.Headers.RetryAfter);
    }

    [Fact]
    public async Task Failed_logins_stay_limited_while_redis_is_down()
    {
        await using var degraded = api.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Redis", "127.0.0.1:1"));
        var client = degraded.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var email = ApiFixture.NewEmail();
        await ApiFixture.RegisterAsync(client, email);

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, email, "wrong-password")).StatusCode);

        await AssertProblemAsync(await LoginAsync(client, email, ApiFixture.Password),
            HttpStatusCode.TooManyRequests, "too_many_attempts");
        Assert.Equal("Degraded", await client.GetStringAsync("/health/ready", Ct));
    }

    [Theory]
    [InlineData("same-site", "http://localhost:8080", HttpStatusCode.Forbidden)]
    [InlineData("cross-site", "https://evil.example", HttpStatusCode.Forbidden)]
    [InlineData("cross-site", null, HttpStatusCode.Forbidden)]
    [InlineData("same-origin", "https://localhost", HttpStatusCode.OK)]
    [InlineData("cross-site", "https://allowed.example", HttpStatusCode.OK)]
    public async Task Refresh_cookie_is_only_honoured_for_trusted_origins(
        string site, string? origin, HttpStatusCode expected)
    {
        await using var app = api.WithWebHostBuilder(
            b => b.UseSetting("Cors:AllowedOrigins:0", "https://allowed.example"));
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });
        var token = CookieValue(await RegisterRawAsync(client, ApiFixture.NewEmail()));
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Cookie", $"{CookieName}={token}");
        request.Headers.Add("Sec-Fetch-Site", site);
        if (origin is not null)
            request.Headers.Add("Origin", origin);

        Assert.Equal(expected, (await client.SendAsync(request, Ct)).StatusCode);

        // A refused request must not have used up the token.
        if (expected == HttpStatusCode.Forbidden)
            Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(client, token)).StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_and_reusing_the_old_token_revokes_the_session()
    {
        var client = api.NewClient(handleCookies: false);
        var first = CookieValue(await RegisterRawAsync(client, ApiFixture.NewEmail()));

        var refreshed = await RefreshAsync(client, first);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = CookieValue(refreshed);
        Assert.NotEqual(first, second);

        await AssertProblemAsync(await RefreshAsync(client, first), HttpStatusCode.Unauthorized, "session_expired");
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, second)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_refreshes_never_issue_two_sessions()
    {
        var client = api.NewClient(handleCookies: false);
        var token = CookieValue(await RegisterRawAsync(client, ApiFixture.NewEmail()));

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => RefreshAsync(client, token)));

        Assert.True(responses.Count(r => r.StatusCode == HttpStatusCode.OK) <= 1);
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token_on_the_server()
    {
        var client = api.NewClient(handleCookies: false);
        var token = CookieValue(await RegisterRawAsync(client, ApiFixture.NewEmail()));

        var logout = await SendWithCookieAsync(client, "/api/auth/logout", token);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, token)).StatusCode);
    }

    [Fact]
    public async Task Refresh_without_a_cookie_returns_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.NewClient().PostAsync("/api/auth/refresh", null, Ct)).StatusCode);

    [Fact]
    public async Task Missing_or_tampered_access_tokens_are_rejected()
    {
        var client = api.NewClient();
        var session = await ApiFixture.RegisterAsync(client);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me", Ct)).StatusCode);

        var parts = session.AccessToken.Split('.');
        var signature = (parts[2][0] == 'A' ? 'B' : 'A') + parts[2][1..];
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", $"{parts[0]}.{parts[1]}.{signature}");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Profile_can_be_renamed()
    {
        var client = api.NewClient();
        Authorize(client, await ApiFixture.RegisterAsync(client));

        var response = await client.PutAsJsonAsync("/api/me", new { fullName = "  New Name " }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("New Name", (await client.GetFromJsonAsync<UserDto>("/api/me", Ct))!.FullName);
    }

    [Fact]
    public async Task Changing_the_password_signs_out_other_devices_only()
    {
        var email = ApiFixture.NewEmail();
        var laptop = api.NewClient();
        var phone = api.NewClient();
        Authorize(laptop, await ApiFixture.RegisterAsync(laptop, email));
        await LoginAsync(phone, email, ApiFixture.Password);

        var change = await laptop.PutAsJsonAsync("/api/me/password",
            new { currentPassword = ApiFixture.Password, newPassword = "a-brand-new-password" }, Ct);

        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.PostAsync("/api/auth/refresh", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.PostAsync("/api/auth/refresh", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(phone, email, ApiFixture.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(phone, email, "a-brand-new-password")).StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_requires_the_current_one()
    {
        var client = api.NewClient();
        Authorize(client, await ApiFixture.RegisterAsync(client));

        var response = await client.PutAsJsonAsync("/api/me/password",
            new { currentPassword = "wrong-password", newPassword = "a-brand-new-password" }, Ct);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest, "validation_failed");
        Assert.True(problem.GetProperty("errors").TryGetProperty("currentPassword", out _));
    }

    [Fact]
    public async Task Neither_passwords_nor_refresh_tokens_are_stored_in_plain_text()
    {
        var email = ApiFixture.NewEmail();
        var token = CookieValue(await RegisterRawAsync(api.NewClient(), email));

        await using var db = api.NewDbContext();
        var user = await db.Users.SingleAsync(u => u.Email == email, Ct);
        var stored = await db.RefreshTokens.SingleAsync(t => t.UserId == user.Id, Ct);

        Assert.DoesNotContain(ApiFixture.Password, user.PasswordHash);
        Assert.NotEqual(token, stored.TokenHash);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_are_public(string path) =>
        Assert.Equal("Healthy", await api.NewClient().GetStringAsync(path, Ct));

    private static void Authorize(HttpClient client, AuthResponse session) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

    private static Task<HttpResponseMessage> RegisterRawAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync("/api/auth/register",
            new { email, fullName = "Test User", password = ApiFixture.Password }, Ct);

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string token) =>
        SendWithCookieAsync(client, "/api/auth/refresh", token);

    private static Task<HttpResponseMessage> SendWithCookieAsync(HttpClient client, string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Cookie", $"{CookieName}={token}");
        return client.SendAsync(request, Ct);
    }

    private static string SetCookie(HttpResponseMessage response) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(CookieName + "="));

    private static string CookieValue(HttpResponseMessage response) =>
        SetCookie(response).Split(';')[0][(CookieName.Length + 1)..];

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        return problem;
    }
}

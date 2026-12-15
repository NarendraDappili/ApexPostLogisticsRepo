using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ApexPost.Api.Controllers.V2;
using ApexPost.Api.IntegrationTests.Endpoints;
using ApexPost.Api.IntegrationTests.Hosting;
using ApexPost.Api.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.IdentityModel.JsonWebTokens;
using Serilog.Events;

namespace ApexPost.Api.IntegrationTests.Security;

/// <summary>
/// Week 6, B1 (D3): POST /api/v2/auth/token signs an admin in with a user name and password and answers with a one-hour
/// token that carries the Admin role and nothing else. A wrong password and an unknown user name get the same 401, the
/// attempts per client are rate limited, and neither the password nor a refused user name is ever logged.
/// </summary>
[Collection(SqlApiCollection.Name)]
public sealed class AdminSignInTests(SqlApiFactory factory)
{
    private const string Path = "/api/v2/auth/token";

    [Fact]
    public async Task The_right_password_gives_a_one_hour_admin_token_the_api_accepts()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.PostAsJsonAsync(Path, new { userName = TestAdminAccounts.UserName, password = TestAdminAccounts.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore, "A token is never cached (RFC 6749 §5.1).");
        var body = await response.JsonAsync();
        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());
        Assert.Equal("Bearer", body.GetProperty("tokenType").GetString());
        Assert.Equal((TestTokens.Issuer, TestTokens.Audience, TestAdminAccounts.UserName), (token.Issuer, Assert.Single(token.Audiences), token.Subject));
        // The Admin role only: no Courier role and no courier ID, so it cannot upload scans under anyone's name.
        Assert.Equal(ApiRoles.Admin, Assert.Single(token.Claims, claim => claim.Type == "role").Value);
        Assert.False(token.TryGetClaim(ApiRoles.CourierIdClaim, out _));
        Assert.Equal(TimeSpan.FromHours(1), token.ValidTo - token.ValidFrom);
        Assert.Equal(token.ValidTo, body.GetProperty("expiresAtUtc").GetDateTimeOffset().UtcDateTime, TimeSpan.FromSeconds(1));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.EncodedToken);
        using var list = await client.GetAsync("/api/v2/shipments");
        using var upload = await client.PostAsync("/api/v2/shipments/APX-99999999/scans", AuthorizationTests.Upload(TestTokens.CourierId));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden), (list.StatusCode, upload.StatusCode));
    }

    [Fact]
    public async Task The_user_name_is_not_case_sensitive_and_the_token_names_the_account_as_configured()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.PostAsJsonAsync(Path, new { userName = TestAdminAccounts.UserName.ToUpperInvariant(), password = TestAdminAccounts.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TestAdminAccounts.UserName, new JsonWebToken((await response.JsonAsync()).GetProperty("accessToken").GetString()).Subject);
    }

    [Theory]
    [InlineData("wrong password for the real user", TestAdminAccounts.UserName, "not-the-password")]
    [InlineData("a user name that does not exist", "no.such.admin", "not-the-password")]
    [InlineData("the real password under another user name", "no.such.admin", null)]
    public async Task Every_refusal_is_the_same_401_so_user_names_cannot_be_found_out(string why, string userName, string? password)
    {
        await using var api = new OfflineApiFactory();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.PostAsJsonAsync(Path, new { userName, password = password ?? TestAdminAccounts.Password });

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, why);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.JsonAsync();
        Assert.Equal(("Sign-in failed.", AuthController.RefusedDetail), (body.GetProperty("title").GetString(), body.GetProperty("detail").GetString()));
        Assert.Equal(["detail", "instance", "status", "title", "traceId", "type"], body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(response.Headers, header => header.Key == "WWW-Authenticate");
    }

    [Theory]
    [InlineData("no user name", null, "something", "userName")]
    [InlineData("no password", TestAdminAccounts.UserName, null, "password")]
    [InlineData("a password beyond 256 characters", TestAdminAccounts.UserName, "LONG", "password")]
    public async Task A_missing_or_oversized_field_is_a_400_naming_it(string why, string? userName, string? password, string field)
    {
        await using var api = new OfflineApiFactory();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.PostAsJsonAsync(Path, new { userName, password = password == "LONG" ? new string('x', 257) : password });

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, why);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty(field, out _), why);
    }

    [Fact]
    public async Task Attempts_beyond_the_limit_get_429_even_with_the_right_password()
    {
        await using var api = new OfflineApiFactory().WithWebHostBuilder(builder => builder.UseSetting(SignInRateLimit.PermitLimitSetting, "3"));
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var refused = await client.PostAsJsonAsync(Path, new { userName = TestAdminAccounts.UserName, password = $"guess-{attempt}" });
            Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        }

        using var response = await client.PostAsJsonAsync(Path, new { userName = TestAdminAccounts.UserName, password = TestAdminAccounts.Password });

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.InRange(int.Parse(Assert.Single(response.Headers.GetValues("Retry-After")), System.Globalization.CultureInfo.InvariantCulture), 1, 60);
        Assert.Equal("Too many sign-in attempts.", (await response.JsonAsync()).GetProperty("title").GetString());
        // The limit is on the sign-in only: the rest of the API is not slowed down.
        client.DefaultRequestHeaders.Authorization = TestTokens.DefaultHeader();
        using var other = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task Neither_a_password_nor_a_refused_user_name_is_logged()
    {
        var logs = new CapturingLoggerProvider();
        await using var api = new OfflineApiFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(logs.AddTo));
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var refused = await client.PostAsJsonAsync(Path, new { userName = "typed.password.by.mistake", password = "wrong-password-for-logging" });
        using var accepted = await client.PostAsJsonAsync(Path, new { userName = TestAdminAccounts.UserName, password = TestAdminAccounts.Password });

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.OK), (refused.StatusCode, accepted.StatusCode));
        var events = logs.Events;
        Assert.Contains(events, logged => logged.Level == LogEventLevel.Warning && logged.RenderMessage().Contains("Admin sign-in refused", StringComparison.Ordinal));
        Assert.Contains(events, logged => logged.MessageTemplate.Text == "Admin {AdminUserName} signed in" && logged.Properties["AdminUserName"].ToString() == $"\"{TestAdminAccounts.UserName}\"");
        string[] secrets = ["typed.password.by.mistake", "wrong-password-for-logging", TestAdminAccounts.Password, (await accepted.JsonAsync()).GetProperty("accessToken").GetString()!];
        Assert.All(events, logged => Assert.All(secrets, secret => Assert.DoesNotContain(secret, Written(logged), StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_sign_in_exists_outside_development_unlike_the_development_tokens(string environment)
    {
        await using var api = new OfflineApiFactory().WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.PostAsJsonAsync(Path, new { userName = TestAdminAccounts.UserName, password = TestAdminAccounts.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void A_plain_password_where_the_hash_belongs_stops_the_start_without_repeating_it()
    {
        const string plain = "plain-text-value-in-config";
        using var api = new OfflineApiFactory().WithWebHostBuilder(builder => builder.UseSetting("AdminAccounts:Accounts:0:PasswordHash", plain));

        var exception = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains("AdminAccounts:Accounts:0:PasswordHash is not a PBKDF2 hash", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(plain, exception.Message, StringComparison.Ordinal);
    }

    private static string Written(LogEvent logged) =>
        string.Join(" ", [logged.RenderMessage(), .. logged.Properties.Select(property => $"{property.Key}={property.Value}"), logged.Exception?.ToString() ?? ""]);
}

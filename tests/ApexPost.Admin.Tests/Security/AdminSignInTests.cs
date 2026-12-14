using ApexPost.Admin.Security;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ApexPost.Admin.Tests.Security;

/// <summary>
/// The panel's side of the sign-in: the API's answer becomes the admin's principal or one fixed message. The messages
/// never say whether the user name or the password was wrong, and an account without the Admin role is refused.
/// </summary>
public sealed class AdminSignInTests
{
    private const string Password = "a-password-for-the-unit-tests";
    private static readonly DateTimeOffset Expires = DateTimeOffset.UtcNow.AddHours(1);
    private readonly Mock<IApexPostClient> _api = new(MockBehavior.Strict);

    [Fact]
    public async Task An_admin_token_signs_in_with_the_tokens_user_and_expiry()
    {
        var token = TestTokens.Admin(Expires);
        _api.Setup(api => api.CreateAccessTokenAsync(It.Is<TokenRequest>(request => request.UserName == "back.office.test" && request.Password == Password), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);

        var result = await SignIn().SignInAsync("back.office.test", Password, CancellationToken.None);

        Assert.Null(result.Error);
        Assert.Equal("back.office.test", result.Principal!.Identity!.Name);
        Assert.True(result.Principal.IsInRole(AdminClaims.AdminRole));
        Assert.Equal(token.AccessToken, AdminClaims.AccessToken(result.Principal));
        Assert.Equal(Expires, result.ExpiresAtUtc);
    }

    [Theory]
    [InlineData(400, AdminSignIn.Refused)]
    [InlineData(401, AdminSignIn.Refused)]
    [InlineData(429, AdminSignIn.TooManyAttempts)]
    [InlineData(500, AdminSignIn.ApiUnavailable)]
    [InlineData(503, AdminSignIn.ApiUnavailable)]
    public async Task An_api_refusal_becomes_one_fixed_message(int status, string message)
    {
        _api.Setup(api => api.CreateAccessTokenAsync(It.IsAny<TokenRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ApexPostApiException("refused", status, null, new Dictionary<string, IEnumerable<string>>(), null));

        var result = await SignIn().SignInAsync("back.office.test", Password, CancellationToken.None);

        Assert.Equal((null, message), (result.Principal, result.Error));
    }

    [Fact]
    public async Task An_unreachable_api_is_logged_and_reported_without_the_password()
    {
        var logger = new RecordingLogger();
        _api.Setup(api => api.CreateAccessTokenAsync(It.IsAny<TokenRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("No connection could be made"));

        var result = await new AdminSignIn(_api.Object, logger).SignInAsync("back.office.test", Password, CancellationToken.None);

        Assert.Equal(AdminSignIn.ApiUnavailable, result.Error);
        var logged = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, logged.Level);
        Assert.IsType<HttpRequestException>(logged.Exception);
        Assert.DoesNotContain(Password, logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_timeout_is_reported_as_the_api_being_unavailable()
    {
        _api.Setup(api => api.CreateAccessTokenAsync(It.IsAny<TokenRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout"));

        var result = await SignIn().SignInAsync("back.office.test", Password, CancellationToken.None);

        Assert.Equal(AdminSignIn.ApiUnavailable, result.Error);
    }

    [Fact]
    public async Task A_sign_in_the_browser_abandoned_is_not_reported_as_an_outage()
    {
        using var abandoned = new CancellationTokenSource();
        await abandoned.CancelAsync();
        _api.Setup(api => api.CreateAccessTokenAsync(It.IsAny<TokenRequest>(), abandoned.Token))
            .ThrowsAsync(new TaskCanceledException());

        await Assert.ThrowsAsync<TaskCanceledException>(() => SignIn().SignInAsync("back.office.test", Password, abandoned.Token));
    }

    [Theory]
    [InlineData("Courier")]
    [InlineData("")]
    public async Task A_token_without_the_admin_role_is_refused(string role)
    {
        _api.Setup(api => api.CreateAccessTokenAsync(It.IsAny<TokenRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestTokens.Response(role.Length == 0 ? TestTokens.Jwt("someone") : TestTokens.Jwt("someone", role), Expires));

        var result = await SignIn().SignInAsync("someone", Password, CancellationToken.None);

        Assert.Equal((null, AdminSignIn.NotAnAdmin), (result.Principal, result.Error));
    }

    [Fact]
    public async Task An_unreadable_token_is_refused()
    {
        _api.Setup(api => api.CreateAccessTokenAsync(It.IsAny<TokenRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestTokens.Response("not-a-jwt", Expires));

        var result = await SignIn().SignInAsync("back.office.test", Password, CancellationToken.None);

        Assert.Equal(AdminSignIn.NotAnAdmin, result.Error);
    }

    private AdminSignIn SignIn() => new(_api.Object, NullLogger<AdminSignIn>.Instance);

    private sealed class RecordingLogger : ILogger<AdminSignIn>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
    }
}

using System.Security.Claims;
using ApexPost.Admin.Security;
using ApexPost.Admin.Tests.Support;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace ApexPost.Admin.Tests.Security;

/// <summary>
/// The API client's bearer token is the signed-in admin's: the circuit's user while an interactive page runs, the
/// request's user while a page is rendered on the server, and nobody's otherwise.
/// </summary>
public sealed class AdminAccessTokensTests
{
    private static readonly DateTimeOffset Expires = DateTimeOffset.UtcNow.AddHours(1);
    private readonly CircuitServicesAccessor _circuit = new();
    private readonly HttpContextAccessor _http = new();

    [Fact]
    public async Task Inside_a_circuit_the_circuits_user_is_used()
    {
        var circuitUser = Admin("circuit-token");
        var state = new Mock<AuthenticationStateProvider>();
        state.Setup(provider => provider.GetAuthenticationStateAsync()).ReturnsAsync(new AuthenticationState(circuitUser));
        _circuit.Services = new ServiceCollection().AddSingleton(state.Object).BuildServiceProvider();
        _http.HttpContext = new DefaultHttpContext { User = Admin("request-token") };

        try
        {
            Assert.Equal(AdminClaims.AccessToken(circuitUser), await Tokens().GetAsync(CancellationToken.None));
        }
        finally
        {
            _circuit.Services = null;
            _http.HttpContext = null;
        }
    }

    [Fact]
    public async Task Outside_a_circuit_the_requests_user_is_used()
    {
        var requestUser = Admin("request-token");
        _http.HttpContext = new DefaultHttpContext { User = requestUser };

        try
        {
            Assert.Equal(AdminClaims.AccessToken(requestUser), await Tokens().GetAsync(CancellationToken.None));
        }
        finally
        {
            _http.HttpContext = null;
        }
    }

    [Fact]
    public async Task Nobody_signed_in_sends_no_token()
    {
        Assert.Null(await Tokens().GetAsync(CancellationToken.None));

        _http.HttpContext = new DefaultHttpContext();
        try
        {
            Assert.Null(await Tokens().GetAsync(CancellationToken.None));
        }
        finally
        {
            _http.HttpContext = null;
        }
    }

    [Fact]
    public async Task The_circuit_handler_sets_the_services_only_while_the_circuit_is_busy()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var handler = new ServicesAccessorCircuitHandler(services, _circuit);
        IServiceProvider? seen = null;

        var run = handler.CreateInboundActivityHandler(_ =>
        {
            seen = _circuit.Services;
            return Task.CompletedTask;
        });
        await run(null!);

        Assert.Same(services, seen);
        Assert.Null(_circuit.Services);
    }

    private AdminAccessTokens Tokens() => new(_circuit, _http);

    private static ClaimsPrincipal Admin(string marker) =>
        AdminClaims.FromToken(TestTokens.Response(TestTokens.Jwt(new Dictionary<string, object> { ["sub"] = marker, ["role"] = "Admin" }), Expires))!;
}

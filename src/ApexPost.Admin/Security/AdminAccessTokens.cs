using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace ApexPost.Admin.Security;

/// <summary>
/// The bearer token for the API client: the signed-in admin's token, from the authentication cookie.
/// <para>
/// The HttpClient factory builds its handlers in a scope of its own, not in the circuit's, so a handler cannot simply
/// ask for the circuit's services. This follows Microsoft's pattern for that ("access server-side Blazor services from
/// a different DI scope"): <see cref="CircuitServicesAccessor"/> holds the current circuit's services while the circuit
/// handles an event, and the token is read from that circuit's user. Outside a circuit (static rendering, and the
/// prerender of an interactive page) the request's own user is used.
/// </para>
/// </summary>
internal sealed class AdminAccessTokens(CircuitServicesAccessor circuit, IHttpContextAccessor http)
{
    public async ValueTask<string?> GetAsync(CancellationToken cancellationToken)
    {
        if (circuit.Services?.GetService<AuthenticationStateProvider>() is { } state)
        {
            return AdminClaims.AccessToken((await state.GetAuthenticationStateAsync()).User);
        }
        return AdminClaims.AccessToken(http.HttpContext?.User);
    }
}

/// <summary>The services of the circuit whose event is running, if any.</summary>
internal sealed class CircuitServicesAccessor
{
    // One accessor is registered, as a singleton, so this one AsyncLocal serves the whole panel.
    private readonly AsyncLocal<IServiceProvider?> _current = new();

    public IServiceProvider? Services
    {
        get => _current.Value;
        set => _current.Value = value;
    }
}

/// <summary>Sets <see cref="CircuitServicesAccessor.Services"/> around everything a circuit does.</summary>
internal sealed class ServicesAccessorCircuitHandler(IServiceProvider services, CircuitServicesAccessor accessor) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            accessor.Services = services;
            try
            {
                await next(context);
            }
            finally
            {
                accessor.Services = null;
            }
        };
}

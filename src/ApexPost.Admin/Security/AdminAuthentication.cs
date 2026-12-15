using ApexPost.Client;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Antiforgery;

namespace ApexPost.Admin.Security;

/// <summary>
/// How the panel signs admins in and out (ADMIN-PANEL.md, Week 6 B1):
/// <list type="bullet">
/// <item>An authentication cookie holds the admin's principal and the API's token. It is encrypted, HttpOnly, sent
/// over HTTPS only, SameSite=Strict, and named with the __Host- prefix, so no subdomain can set or read it.</item>
/// <item>It expires with the token: one hour after sign-in, with no sliding renewal. An expired cookie sends the next
/// request to /login?returnUrl=...&amp;expired=true, which says "Your session has expired".</item>
/// <item>A 401 from the API while a page is open (the token expired or was refused) goes to /session-expired, which
/// signs out and does the same.</item>
/// <item>Sign-out is a POST with an antiforgery token.</item>
/// </list>
/// </summary>
internal static class AdminAuthentication
{
    public const string CookieName = "__Host-apexpost-admin";
    public const string LoginPath = "/login";
    public const string LogoutPath = "/logout";
    public const string SessionExpiredPath = "/session-expired";
    public const string AccessDeniedPath = "/access-denied";

    public static IServiceCollection AddAdminAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.Path = "/";
                options.LoginPath = LoginPath;
                options.LogoutPath = LogoutPath;
                options.AccessDeniedPath = AccessDeniedPath;
                options.ReturnUrlParameter = "returnUrl";
                // The token's own expiry is the session's: it is set on each sign-in, and never extended.
                options.SlidingExpiration = false;
                options.Events.OnRedirectToLogin = RedirectToLoginAsync;
            });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddCascadingAuthenticationState();
        services.AddHttpContextAccessor();
        services.AddSingleton<CircuitServicesAccessor>();
        services.AddScoped<CircuitHandler, ServicesAccessorCircuitHandler>();
        services.AddSingleton<AdminAccessTokens>();
        services.AddScoped<AdminSignIn>();
        return services;
    }

    /// <summary>The API client, sending the signed-in admin's token with every request.</summary>
    public static IServiceCollection AddAdminApiClient(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(AdminApiOptions.Section).Get<AdminApiOptions>() ?? new AdminApiOptions();
        services.AddApexPostClient(options.Validated())
            .WithBearerToken((provider, cancellationToken) => provider.GetRequiredService<AdminAccessTokens>().GetAsync(cancellationToken));
        return services;
    }

    public static IEndpointRouteBuilder MapAdminSignOut(this IEndpointRouteBuilder endpoints)
    {
        // A form post with an antiforgery token: no other site can sign an admin out. The antiforgery middleware only
        // records its check, and minimal APIs act on it only when they bind a form, which this endpoint does not; so
        // the endpoint asks for the check (metadata) and refuses the request itself unless it passed.
        endpoints.MapPost(LogoutPath, async (HttpContext context) =>
        {
            if (context.Features.Get<IAntiforgeryValidationFeature>() is not { IsValid: true })
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The sign-out form has expired.",
                    detail: "Reload the page and sign out again.");
            }

            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.LocalRedirect(LoginPath + "?signedOut=true");
        }).AllowAnonymous().WithMetadata(new RequireAntiforgeryTokenAttribute(required: true));

        // Where a page goes when the API refused the token. The cookie is SameSite=Strict, so a link from another site
        // arrives without it, and this signs no one out.
        endpoints.MapGet(SessionExpiredPath, async (string? returnUrl, HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.LocalRedirect(ReturnUrls.LoginFor(returnUrl, expired: true));
        }).AllowAnonymous();
        return endpoints;
    }

    // A request that brought the cookie but was not authenticated by it: the session has expired (or the cookie was
    // tampered with), so the sign-in page says so. The stale cookie is removed.
    private static Task RedirectToLoginAsync(RedirectContext<CookieAuthenticationOptions> context)
    {
        var request = context.Request;
        var expired = request.Cookies.ContainsKey(CookieName);
        if (expired) context.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/", Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict });
        context.Response.Redirect(ReturnUrls.LoginFor(request.PathBase + request.Path + request.QueryString, expired));
        return Task.CompletedTask;
    }
}

/// <summary>The ApexPostApi section: where the API is.</summary>
internal sealed class AdminApiOptions
{
    public const string Section = "ApexPostApi";

    public Uri? BaseAddress { get; set; }

    /// <summary>The base address, after checking it is absolute and HTTPS, or plain HTTP to this machine only.</summary>
    public Uri Validated() => BaseAddress switch
    {
        null => throw new InvalidOperationException($"{Section}:BaseAddress is not configured, for example https://localhost:7245/."),
        { IsAbsoluteUri: false } => throw new InvalidOperationException($"{Section}:BaseAddress must be an absolute URL such as https://localhost:7245/."),
        var address when !BearerTokenHandler.IsSafeForSecrets(address) =>
            throw new InvalidOperationException($"{Section}:BaseAddress must use https://: every request carries an admin's token. Plain http:// is allowed only for this machine."),
        var address => address,
    };
}

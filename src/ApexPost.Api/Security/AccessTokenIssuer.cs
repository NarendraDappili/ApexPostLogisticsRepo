using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ApexPost.Api.Security;

/// <summary>
/// Signs the API's own access tokens: the admin sign-in (POST /api/v2/auth/token) and, in Development, POST /dev/token.
/// A token is signed with the first configured signing key, for the configured issuer and audience, so it passes the
/// same validation as any other bearer token (<see cref="AuthenticationRegistration"/>).
/// </summary>
public sealed class AccessTokenIssuer(IOptionsMonitor<JwtBearerOptions> bearer, TimeProvider clock)
{
    /// <summary>As short as a real identity provider's access tokens: a lost token is useless after an hour.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    /// <summary>A token for <paramref name="subject"/> with these roles, and the courier ID when given, valid for <see cref="Lifetime"/>.</summary>
    public AccessToken Issue(string subject, IReadOnlyCollection<string> roles, string? courierId = null)
    {
        var parameters = bearer.Get(JwtBearerDefaults.AuthenticationScheme).TokenValidationParameters;
        var key = parameters.IssuerSigningKeys?.FirstOrDefault() ?? parameters.IssuerSigningKey
            ?? throw new InvalidOperationException("No signing key is configured; run dotnet user-jwts create --project src/ApexPost.Api.");
        var now = clock.GetUtcNow();
        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = subject,
            [JwtRegisteredClaimNames.Name] = subject,
            ["role"] = roles.Distinct(StringComparer.Ordinal).ToArray(),
        };
        if (!string.IsNullOrWhiteSpace(courierId)) claims[ApiRoles.CourierIdClaim] = courierId;

        var expires = now + Lifetime;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = parameters.ValidIssuer ?? parameters.ValidIssuers?.First(),
            Audience = parameters.ValidAudience ?? parameters.ValidAudiences?.First(),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        });
        return new AccessToken(token, expires);
    }
}

/// <summary>A signed JWT and the moment it stops being accepted.</summary>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAtUtc);

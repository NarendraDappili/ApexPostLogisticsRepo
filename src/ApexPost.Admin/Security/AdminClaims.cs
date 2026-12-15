using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ApexPost.Client;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ApexPost.Admin.Security;

/// <summary>
/// The signed-in admin, as the panel's authentication cookie holds it: the user name and roles from the API's token,
/// and the token itself, which the API client sends as the bearer token. The cookie is encrypted with ASP.NET Core
/// data protection and HttpOnly, so the token never reaches the browser's script or storage (ADMIN-PANEL.md).
/// </summary>
internal static class AdminClaims
{
    /// <summary>The role every page of the panel requires; the API issues it to admin accounts only.</summary>
    public const string AdminRole = "Admin";

    /// <summary>The API's access token. Never logged: no log property reads it, and the masking would hide a JWT.</summary>
    public const string AccessTokenClaim = "apexpost.access_token";

    /// <summary>When the access token expires, in ISO 8601, so a page can say how long the session has left.</summary>
    public const string ExpiresClaim = "apexpost.access_token_expires";

    /// <summary>
    /// The principal for a token the API has just issued. The token's claims are read, not validated: the panel holds
    /// no signing key, and the API validates the token on every call. Null if the token is unreadable.
    /// </summary>
    public static ClaimsPrincipal? FromToken(TokenResponse token)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (ReadPayload(token.AccessToken) is not { } payload) return null;

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, payload.TryGetProperty("sub", out var subject) ? subject.GetString() ?? string.Empty : string.Empty),
            new(AccessTokenClaim, token.AccessToken),
            new(ExpiresClaim, token.ExpiresAtUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture)),
        };
        if (payload.TryGetProperty("role", out var roles))
        {
            IEnumerable<string?> names = roles.ValueKind == JsonValueKind.Array ? roles.EnumerateArray().Select(role => role.GetString()) : [roles.GetString()];
            claims.AddRange(names.Where(name => !string.IsNullOrEmpty(name)).Select(name => new Claim(ClaimTypes.Role, name!)));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role));
    }

    /// <summary>The access token of a signed-in admin, or null.</summary>
    public static string? AccessToken(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true ? user.FindFirst(AccessTokenClaim)?.Value : null;

    /// <summary>When the signed-in admin's token expires, or null.</summary>
    public static DateTimeOffset? ExpiresAt(ClaimsPrincipal? user) =>
        DateTimeOffset.TryParse(user?.FindFirst(ExpiresClaim)?.Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var expires) ? expires : null;

    // A JWT is header.payload.signature, each base64url-encoded; the payload is a JSON object of claims.
    private static JsonElement? ReadPayload(string? jwt)
    {
        var parts = jwt?.Split('.');
        if (parts is not { Length: 3 }) return null;
        try
        {
            var base64 = parts[1].Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
            using var document = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(base64)));
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }
}

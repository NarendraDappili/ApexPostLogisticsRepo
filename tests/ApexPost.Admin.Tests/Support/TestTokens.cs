using System.Text;
using System.Text.Json;
using ApexPost.Client;

namespace ApexPost.Admin.Tests.Support;

/// <summary>
/// Tokens shaped like the API's: header.payload.signature, base64url. The panel reads the payload without validating
/// the signature (the API does that on every call), so the signature here is a fixed placeholder.
/// </summary>
internal static class TestTokens
{
    public const string AdminUserName = "back.office.test";

    public static string Jwt(string subject, params string[] roles) => Jwt(new Dictionary<string, object> { ["sub"] = subject, ["role"] = roles });

    public static string Jwt(IReadOnlyDictionary<string, object> payload) =>
        $"{Base64Url("""{"alg":"HS256","typ":"JWT"}""")}.{Base64Url(JsonSerializer.Serialize(payload))}.test-signature";

    public static TokenResponse Response(string accessToken, DateTimeOffset expiresAtUtc) =>
        new() { AccessToken = accessToken, TokenType = "Bearer", ExpiresAtUtc = expiresAtUtc };

    public static TokenResponse Admin(DateTimeOffset expiresAtUtc) => Response(Jwt(AdminUserName, "Admin"), expiresAtUtc);

    private static string Base64Url(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

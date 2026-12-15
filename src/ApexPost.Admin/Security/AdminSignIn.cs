using System.Security.Claims;
using ApexPost.Client;

namespace ApexPost.Admin.Security;

/// <summary>
/// Checks a user name and password with the API (POST /api/v2/auth/token) and turns the answer into the admin's
/// principal, or into a message the sign-in page shows. The messages never say which of the two was wrong: the API
/// does not say either.
/// </summary>
internal sealed partial class AdminSignIn(IApexPostClient api, ILogger<AdminSignIn> logger)
{
    public const string Refused = "The user name or password is incorrect.";
    public const string TooManyAttempts = "Too many sign-in attempts. Wait a minute, then try again.";
    public const string NotAnAdmin = "This account cannot use the admin panel.";
    public const string ApiUnavailable = "The ApexPost API cannot be reached, so nobody can sign in at the moment. Try again shortly.";

    public async Task<AdminSignInResult> SignInAsync(string userName, string password, CancellationToken cancellationToken)
    {
        TokenResponse token;
        try
        {
            token = await api.CreateAccessTokenAsync(new TokenRequest { UserName = userName, Password = password }, cancellationToken);
        }
        catch (ApexPostApiException refused) when (refused.StatusCode is 400 or 401)
        {
            return AdminSignInResult.Failed(Refused);
        }
        catch (ApexPostApiException limited) when (limited.StatusCode == 429)
        {
            return AdminSignInResult.Failed(TooManyAttempts);
        }
        catch (Exception exception) when (exception is HttpRequestException or ApexPostApiException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // The exception's text is masked by the logging (OBSERVABILITY.md); the password is not in it.
            LogApiUnavailable(logger, exception);
            return AdminSignInResult.Failed(ApiUnavailable);
        }

        var principal = AdminClaims.FromToken(token);
        // The API gives admin accounts the Admin role only; a token without it is refused here too.
        if (principal is null || !principal.IsInRole(AdminClaims.AdminRole)) return AdminSignInResult.Failed(NotAnAdmin);
        return AdminSignInResult.SignedIn(principal, token.ExpiresAtUtc);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The admin sign-in could not reach the API")]
    private static partial void LogApiUnavailable(ILogger logger, Exception exception);
}

/// <summary>Either a principal and its expiry, or the message to show.</summary>
internal sealed record AdminSignInResult(ClaimsPrincipal? Principal, DateTimeOffset ExpiresAtUtc, string? Error)
{
    public static AdminSignInResult SignedIn(ClaimsPrincipal principal, DateTimeOffset expiresAtUtc) => new(principal, expiresAtUtc, null);

    public static AdminSignInResult Failed(string error) => new(null, default, error);
}

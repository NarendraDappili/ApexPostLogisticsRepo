using System.Net.Mime;
using ApexPost.Api.Contracts.V2;
using ApexPost.Api.Security;
using ApexPost.Api.Versioning;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ApexPost.Api.Controllers.V2;

/// <summary>
/// The admin panel's sign-in (Week 6, B1): a user name and password in, a one-hour Admin token out. The accounts are
/// the configured <see cref="AdminAccounts"/>. Every failure gets the same 401, whether the user name exists or not,
/// and the attempts per client are limited (<see cref="SignInRateLimit"/>). Version 2 only: version 1 is deprecated,
/// and a new operation there would be deprecated from its first day.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V2)]
[Route("api/v{version:apiVersion}/auth")]
[Tags("Authentication")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, MediaTypeNames.Application.ProblemJson)]
public sealed partial class AuthController(AdminAccounts accounts, AccessTokenIssuer issuer, ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>The one answer to every refused sign-in, so it never says which part was wrong.</summary>
    public const string RefusedDetail = "The user name or password is incorrect.";

    /// <remarks>
    /// For the admin panel. Send an admin account's user name and password; the answer is a JWT with the Admin role,
    /// valid for one hour, to send in the Authorization header as a Bearer token. A wrong user name and a wrong password get the
    /// same 401. Five attempts per minute are allowed from one address; more get a 429 with Retry-After.
    /// </remarks>
    /// <param name="request">The user name and password.</param>
    /// <response code="200">Signed in: the access token and when it expires. Not to be cached.</response>
    /// <response code="400">The user name or password is missing or too long.</response>
    /// <response code="401">The user name or password is incorrect.</response>
    /// <response code="429">Too many attempts from this address. Wait for the seconds in Retry-After.</response>
    /// <response code="500">An unexpected server error. Quote the traceId when reporting it.</response>
    [AllowAnonymous]
    [EnableRateLimiting(SignInRateLimit.PolicyName)]
    [HttpPost("token", Name = "CreateAccessToken")]
    [EndpointSummary("Sign in as an admin and get an access token")]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, MediaTypeNames.Application.ProblemJson)]
    public ActionResult<TokenResponse> CreateAccessToken(TokenRequest request)
    {
        // RFC 6749 §5.1: a response that carries a token is never stored by a browser or a proxy.
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";

        var userName = accounts.Verify(request.UserName!, request.Password!);
        if (userName is null)
        {
            // Neither the user name nor the password is logged: a password is often typed into the wrong field.
            LogRefused(logger);
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign-in failed.", detail: RefusedDetail);
        }

        var token = issuer.Issue(userName, [ApiRoles.Admin]);
        LogSignedIn(logger, userName);
        return Ok(new TokenResponse(token.Value, "Bearer", token.ExpiresAtUtc));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin sign-in refused: wrong user name or password")]
    private static partial void LogRefused(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin {AdminUserName} signed in")]
    private static partial void LogSignedIn(ILogger logger, string adminUserName);
}

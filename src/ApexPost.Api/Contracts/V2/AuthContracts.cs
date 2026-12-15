using System.ComponentModel.DataAnnotations;
using ApexPost.Api.Security;

namespace ApexPost.Api.Contracts.V2;

/// <summary>An admin's user name and password, sent to get an access token.</summary>
public sealed class TokenRequest
{
    /// <summary>The admin account's user name: letters, digits and . _ - @, up to 64 characters.</summary>
    /// <example>back.office</example>
    [Required]
    [StringLength(AdminAccounts.MaximumUserNameLength)]
    public string? UserName { get; init; }

    /// <summary>The account's password. It is checked against a salted hash and never stored or logged.</summary>
    /// <example>a-long-pass-phrase</example>
    [Required]
    [StringLength(MaximumPasswordLength)]
    public string? Password { get; init; }

    /// <summary>A pass phrase can be long; 256 characters is far beyond any real one.</summary>
    internal const int MaximumPasswordLength = 256;
}

/// <summary>An access token for the admin panel.</summary>
/// <param name="AccessToken">The JWT to send in the Authorization header as a Bearer token. It carries the Admin role only.</param>
/// <param name="TokenType">Always Bearer.</param>
/// <param name="ExpiresAtUtc">When the token stops being accepted, one hour after it was issued. Sign in again then.</param>
public sealed record TokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAtUtc);

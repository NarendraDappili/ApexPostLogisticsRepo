using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ApexPost.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace ApexPost.Api.Security;

/// <summary>
/// The AdminAccounts configuration section: the back-office users who may sign in to the admin panel. Each entry is
/// a user name and a PBKDF2 hash of the password, never the password itself. In Development they are user-secrets
/// (scripts/admin/Set-AdminAccount.ps1 writes them); elsewhere they come from the deployment's configuration. None is
/// ever committed.
/// </summary>
public sealed class AdminAccountOptions
{
    /// <summary>The configuration section: AdminAccounts.</summary>
    public const string Section = "AdminAccounts";

    /// <summary>The accounts, from AdminAccounts:Accounts:0, :1 and so on.</summary>
    public List<AdminAccountEntry> Accounts { get; set; } = [];
}

/// <summary>A user name, which may be logged once signed in, and a password hash, which never is.</summary>
public sealed class AdminAccountEntry
{
    /// <summary>The name the admin signs in with.</summary>
    public string? UserName { get; set; }

    /// <summary>The PBKDF2 hash of the password, as Pbkdf2PasswordHasher writes it.</summary>
    public string? PasswordHash { get; set; }
}

internal static class AdminAccountRegistration
{
    public static IServiceCollection AddAdminAccounts(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AdminAccountOptions>(configuration.GetSection(AdminAccountOptions.Section));
        services.AddSingleton<AdminAccounts>();
        return services;
    }
}

/// <summary>
/// Checks a user name and password against the configured admin accounts (POST /api/v2/auth/token). The accounts are
/// checked at start-up, so a plain password or a malformed hash in the configuration stops the API with its reason.
/// <para>
/// An unknown user name costs as much as a known one: its password is checked against a hash of a random value made
/// with the same work factor. So neither the answer nor its timing tells a caller which user names exist.
/// </para>
/// </summary>
public sealed partial class AdminAccounts
{
    /// <summary>Letters, digits and . _ - @, as in an email-style or dotted user name; at most 64 characters.</summary>
    public const int MaximumUserNameLength = 64;

    private readonly Dictionary<string, string> _hashes;
    private readonly string _unknownUserHash;
    private readonly Pbkdf2PasswordHasher _verifier = new();

    /// <summary>Checks the configured accounts; throws, naming the setting but never its value, if one is not valid.</summary>
    public AdminAccounts(IOptions<AdminAccountOptions> options, ILogger<AdminAccounts> logger)
    {
        var entries = options.Value.Accounts;
        var problems = new List<string>();
        for (var i = 0; i < entries.Count; i++)
        {
            var where = $"{AdminAccountOptions.Section}:Accounts:{i}";
            if (!IsUserName(entries[i].UserName)) problems.Add($"{where}:UserName is missing or not a valid user name");
            // Only the shape is reported: the message must never contain the value, which may be a real password.
            if (Pbkdf2PasswordHasher.IterationsOf(entries[i].PasswordHash) is null) problems.Add($"{where}:PasswordHash is not a PBKDF2 hash");
        }

        if (entries.Select(entry => entry.UserName?.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() < entries.Count) problems.Add("two accounts have the same user name");
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                $"The admin accounts are not valid: {string.Join("; ", problems)}. Each account needs a user name and the PBKDF2 hash of its "
                + "password, never the password itself: run scripts/admin/Set-AdminAccount.ps1 (SECURITY.md).");
        }

        _hashes = entries.ToDictionary(entry => entry.UserName!.Trim(), entry => entry.PasswordHash!.Trim(), StringComparer.OrdinalIgnoreCase);
        var iterations = _hashes.Values.Select(hash => Pbkdf2PasswordHasher.IterationsOf(hash)!.Value).DefaultIfEmpty(Pbkdf2PasswordHasher.DefaultIterations).Max();
        _unknownUserHash = new Pbkdf2PasswordHasher(Math.Max(iterations, 10_000)).Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        if (_hashes.Count == 0)
        {
            logger.LogWarning("No admin accounts are configured ({Section}:Accounts), so every admin sign-in is refused with 401", AdminAccountOptions.Section);
        }
    }

    /// <summary>The account's user name as configured, or null when the user name or the password is wrong.</summary>
    public string? Verify(string userName, string password)
    {
        var known = _hashes.TryGetValue(userName.Trim(), out var hash);
        var verified = _verifier.Verify(password, known ? hash : _unknownUserHash);
        return known && verified ? _hashes.Keys.First(name => string.Equals(name, userName.Trim(), StringComparison.OrdinalIgnoreCase)) : null;
    }

    /// <summary>True for 1 to 64 letters, digits and . _ - @.</summary>
    public static bool IsUserName(string? value) => value is not null && UserNamePattern().IsMatch(value.Trim());

    [GeneratedRegex("^[A-Za-z0-9._@-]{1,64}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex UserNamePattern();
}

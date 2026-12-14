using System.Security.Cryptography;
using ApexPost.Infrastructure.Security;
using Microsoft.AspNetCore.Hosting;

namespace ApexPost.Api.IntegrationTests.Hosting;

/// <summary>
/// An admin account for the test hosts, given to the API through the same AdminAccounts settings a developer puts in
/// user-secrets. The password is made up for each test run, and only its hash is configured, as in real use. The
/// hash uses the hasher's lowest work factor, so the sign-in tests stay fast; the format is the real one.
/// </summary>
internal static class TestAdminAccounts
{
    public const string UserName = "back.office.test";

    public static readonly string Password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));

    private static readonly string PasswordHash = new Pbkdf2PasswordHasher(10_000).Hash(Password);

    /// <summary>Also lifts the sign-in rate limit, which has its own test, so other tests never meet it.</summary>
    public static void Configure(IWebHostBuilder builder)
    {
        builder.UseSetting("AdminAccounts:Accounts:0:UserName", UserName);
        builder.UseSetting("AdminAccounts:Accounts:0:PasswordHash", PasswordHash);
        builder.UseSetting("Authentication:SignInRateLimit:PermitLimit", "1000");
    }
}

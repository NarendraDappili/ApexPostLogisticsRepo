using System.Security.Cryptography;
using ApexPost.Api.Security;
using ApexPost.Infrastructure.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ApexPost.UnitTests.Api.Security;

/// <summary>
/// Week 6, B1: the admin accounts behind POST /api/v2/auth/token. They are checked when the API starts, and a bad
/// entry stops it with a reason that names the setting but never repeats its value. Signing in compares the password
/// with the stored hash only; the user name is matched without regard to case.
/// </summary>
public sealed class AdminAccountsTests
{
    private static readonly string Password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
    private static readonly string Hash = new Pbkdf2PasswordHasher(10_000).Hash(Password);

    [Fact]
    public void The_right_password_signs_in_under_the_configured_user_name_whatever_its_case()
    {
        var accounts = Accounts(("Back.Office", Hash));

        Assert.Equal("Back.Office", accounts.Verify("back.office", Password));
        Assert.Equal("Back.Office", accounts.Verify(" BACK.OFFICE ", Password));
    }

    [Theory]
    [InlineData("wrong password", "Back.Office", "not-the-password")]
    [InlineData("unknown user", "someone.else", null)]
    [InlineData("empty password", "Back.Office", "")]
    public void Anything_else_is_refused(string why, string userName, string? password)
    {
        var accounts = Accounts(("Back.Office", Hash));

        Assert.True(accounts.Verify(userName, password ?? Password) is null, why);
    }

    [Fact]
    public void With_no_accounts_every_sign_in_is_refused_and_the_start_is_not_stopped()
    {
        Assert.Null(Accounts().Verify("anyone", Password));
    }

    [Theory]
    [InlineData("a plain password", "Back.Office", "plain-password-in-config", "AdminAccounts:Accounts:0:PasswordHash is not a PBKDF2 hash")]
    [InlineData("no hash", "Back.Office", null, "AdminAccounts:Accounts:0:PasswordHash is not a PBKDF2 hash")]
    [InlineData("no user name", null, "HASH", "AdminAccounts:Accounts:0:UserName is missing or not a valid user name")]
    [InlineData("a space in the user name", "back office", "HASH", "AdminAccounts:Accounts:0:UserName is missing or not a valid user name")]
    public void A_bad_entry_stops_the_start_naming_the_setting_but_not_the_value(string why, string? userName, string? passwordHash, string reason)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Accounts((userName, passwordHash == "HASH" ? Hash : passwordHash)));

        Assert.True(exception.Message.Contains(reason, StringComparison.Ordinal), why);
        if (passwordHash is not null and not "HASH") Assert.DoesNotContain(passwordHash, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_accounts_with_one_user_name_in_different_cases_stop_the_start()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Accounts(("back.office", Hash), ("Back.Office", Hash)));

        Assert.Contains("two accounts have the same user name", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("dotted", "back.office", true)]
    [InlineData("email style", "admin@apexpost.example", true)]
    [InlineData("64 characters", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", true)]
    [InlineData("65 characters", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false)]
    [InlineData("markup", "<script>", false)]
    [InlineData("empty", "", false)]
    public void A_user_name_is_letters_digits_and_a_few_marks(string why, string value, bool valid)
    {
        Assert.True(AdminAccounts.IsUserName(value) == valid, why);
    }

    private static AdminAccounts Accounts(params (string? UserName, string? PasswordHash)[] entries) =>
        new(Options.Create(new AdminAccountOptions { Accounts = [.. entries.Select(entry => new AdminAccountEntry { UserName = entry.UserName, PasswordHash = entry.PasswordHash })] }),
            NullLogger<AdminAccounts>.Instance);
}

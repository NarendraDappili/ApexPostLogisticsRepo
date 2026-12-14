using System.Security.Claims;
using ApexPost.Admin.Security;
using ApexPost.Admin.Tests.Support;

namespace ApexPost.Admin.Tests.Security;

/// <summary>The principal the cookie holds is read from the API's token: user name, roles, the token and its expiry.</summary>
public sealed class AdminClaimsTests
{
    private static readonly DateTimeOffset Expires = new(2026, 12, 14, 15, 30, 0, TimeSpan.Zero);

    [Fact]
    public void The_principal_carries_the_subject_roles_token_and_expiry()
    {
        var token = TestTokens.Response(TestTokens.Jwt("back.office.test", "Admin", "Auditor"), Expires);

        var user = AdminClaims.FromToken(token)!;

        Assert.True(user.Identity!.IsAuthenticated);
        Assert.Equal("back.office.test", user.Identity.Name);
        Assert.True(user.IsInRole("Admin"));
        Assert.True(user.IsInRole("Auditor"));
        Assert.Equal(token.AccessToken, AdminClaims.AccessToken(user));
        Assert.Equal(Expires, AdminClaims.ExpiresAt(user));
    }

    [Fact]
    public void A_single_role_written_as_a_string_is_read_too()
    {
        var token = TestTokens.Response(TestTokens.Jwt(new Dictionary<string, object> { ["sub"] = "back.office.test", ["role"] = "Admin" }), Expires);

        Assert.True(AdminClaims.FromToken(token)!.IsInRole("Admin"));
    }

    [Fact]
    public void A_token_without_roles_gives_a_principal_with_no_role()
    {
        var token = TestTokens.Response(TestTokens.Jwt(new Dictionary<string, object> { ["sub"] = "back.office.test" }), Expires);

        var user = AdminClaims.FromToken(token)!;

        Assert.DoesNotContain(user.Claims, claim => claim.Type == ClaimTypes.Role);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-jwt")]
    [InlineData("a.b")]
    [InlineData("a.%%%.c")]
    [InlineData("a.bm90IGpzb24.c")]
    [InlineData("a.WzEsMl0.c")]
    public void An_unreadable_token_gives_no_principal(string accessToken) =>
        Assert.Null(AdminClaims.FromToken(TestTokens.Response(accessToken, Expires)));

    [Fact]
    public void Nobody_who_is_not_signed_in_has_a_token_or_expiry()
    {
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AdminClaims.AccessTokenClaim, "x")]));

        Assert.Null(AdminClaims.AccessToken(anonymous));
        Assert.Null(AdminClaims.AccessToken(null));
        Assert.Null(AdminClaims.ExpiresAt(new ClaimsPrincipal(new ClaimsIdentity())));
    }
}

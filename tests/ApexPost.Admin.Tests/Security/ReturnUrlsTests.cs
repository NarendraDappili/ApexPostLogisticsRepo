using ApexPost.Admin.Security;

namespace ApexPost.Admin.Tests.Security;

/// <summary>The sign-in page follows a returnUrl to a page of this site only: it cannot be used as an open redirect.</summary>
public sealed class ReturnUrlsTests
{
    [Theory]
    [InlineData("/", "/")]
    [InlineData("/shipments", "/shipments")]
    [InlineData("/shipments?status=Delivered&page=2", "/shipments?status=Delivered&page=2")]
    [InlineData("/shipments#top", "/shipments#top")]
    public void A_path_on_this_site_is_followed(string returnUrl, string expected) =>
        Assert.Equal(expected, ReturnUrls.Local(returnUrl));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://evil.example/")]
    [InlineData("http://localhost/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/shipments\r\nSet-Cookie: x=1")]
    [InlineData("/shipments\tx")]
    public void Anything_else_goes_to_the_home_page(string? returnUrl) =>
        Assert.Equal("/", ReturnUrls.Local(returnUrl));

    [Theory]
    [InlineData(null, false, "/login")]
    [InlineData("/", false, "/login")]
    [InlineData("/", true, "/login?expired=true")]
    [InlineData("/shipments?page=2", false, "/login?returnUrl=%2Fshipments%3Fpage%3D2")]
    [InlineData("/shipments?page=2", true, "/login?returnUrl=%2Fshipments%3Fpage%3D2&expired=true")]
    [InlineData("//evil.example/", true, "/login?expired=true")]
    public void The_sign_in_link_carries_a_local_return_url_and_the_expired_flag(string? returnUrl, bool expired, string expected) =>
        Assert.Equal(expected, ReturnUrls.LoginFor(returnUrl, expired));
}

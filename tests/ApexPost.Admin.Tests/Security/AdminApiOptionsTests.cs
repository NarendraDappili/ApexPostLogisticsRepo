using ApexPost.Admin.Security;

namespace ApexPost.Admin.Tests.Security;

/// <summary>Every API request carries an admin's token, so the panel refuses to start with an address that would leak it.</summary>
public sealed class AdminApiOptionsTests
{
    [Theory]
    [InlineData("https://api.apexpost.example/")]
    [InlineData("https://localhost:7245/")]
    [InlineData("http://localhost:5245/")]
    [InlineData("http://127.0.0.1:5245/")]
    public void Https_or_this_machine_is_accepted(string address) =>
        Assert.Equal(new Uri(address), new AdminApiOptions { BaseAddress = new Uri(address) }.Validated());

    [Fact]
    public void A_missing_address_is_refused() =>
        Assert.Contains("ApexPostApi:BaseAddress is not configured", Assert.Throws<InvalidOperationException>(() => new AdminApiOptions().Validated()).Message, StringComparison.Ordinal);

    [Fact]
    public void A_relative_address_is_refused() =>
        Assert.Contains("absolute URL", Assert.Throws<InvalidOperationException>(() => new AdminApiOptions { BaseAddress = new Uri("api/", UriKind.Relative) }.Validated()).Message, StringComparison.Ordinal);

    [Fact]
    public void Plain_http_to_another_machine_is_refused() =>
        Assert.Contains("must use https://", Assert.Throws<InvalidOperationException>(() => new AdminApiOptions { BaseAddress = new Uri("http://api.apexpost.example/") }.Validated()).Message, StringComparison.Ordinal);
}

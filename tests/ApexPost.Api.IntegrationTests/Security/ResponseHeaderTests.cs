using System.Net;
using System.Net.Http.Json;
using ApexPost.Api.IntegrationTests.Endpoints;
using ApexPost.Api.IntegrationTests.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApexPost.Api.IntegrationTests.Security;

/// <summary>
/// SF-18 and SF-19, found with Burp (docs/week6/burp): every answer of the API, errors included, says no-store,
/// nosniff and no framing, and none names the server software. An answer with a recipient's details is never cached.
/// </summary>
[Collection(SqlApiCollection.Name)]
public sealed class ResponseHeaderTests(SqlApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task A_shipment_with_personal_data_is_never_cached_sniffed_or_framed()
    {
        using var created = await _client.CreateAsync("APX-24800001");
        created.EnsureSuccessStatusCode();

        using var response = await _client.GetAsync("/api/v2/shipments/APX-24800001");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertDataHeaders(response);
    }

    [Theory]
    [InlineData("/api/v2/shipments", "no token", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v2/shipments/APX-24899999", "unknown shipment", HttpStatusCode.NotFound)]
    [InlineData("/api/v2/shipments?status=Lost", "invalid filter", HttpStatusCode.BadRequest)]
    [InlineData("/health", "health check", HttpStatusCode.OK)]
    public async Task Every_other_answer_has_the_same_headers(string path, string situation, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var client = factory.CreateClient();
        if (situation == "no token") client.DefaultRequestHeaders.Authorization = null;

        using var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
        AssertDataHeaders(response);
    }

    [Fact]
    public async Task The_swagger_ui_page_may_run_its_scripts_but_may_not_be_framed()
    {
        using var response = await _client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("frame-ancestors 'none'", Single(response, "Content-Security-Policy"));
        Assert.Equal("DENY", Single(response, "X-Frame-Options"));
    }

    [Fact]
    public async Task An_endpoint_that_sets_its_own_cache_control_keeps_it()
    {
        // The sign-in sets no-store itself; the middleware does not add a second value.
        using var response = await _client.PostAsync("/api/v2/auth/token", JsonContent.Create(new { userName = "nobody.here", password = "not-a-password-123" }));

        Assert.Equal("no-store", Assert.Single(response.Headers.CacheControl!.ToString().Split(',')).Trim());
    }

    [Fact]
    public void Kestrel_sends_no_server_header() =>
        Assert.False(factory.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value.AddServerHeader);

    private static void AssertDataHeaders(HttpResponseMessage response)
    {
        // A 404 from the shipment cache path already says "no-store, no-cache"; the middleware keeps it.
        Assert.True(response.Headers.CacheControl?.NoStore, "Cache-Control must include no-store");
        Assert.Equal("nosniff", Single(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Single(response, "X-Frame-Options"));
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", Single(response, "Content-Security-Policy"));
        Assert.Equal("no-referrer", Single(response, "Referrer-Policy"));
        Assert.False(response.Headers.Contains("Server"));
    }

    private static string Single(HttpResponseMessage response, string name) =>
        Assert.Single(response.Headers.TryGetValues(name, out var values) ? values : response.Content.Headers.GetValues(name));
}

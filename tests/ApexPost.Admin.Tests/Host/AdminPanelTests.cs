using System.Net;
using System.Text.RegularExpressions;
using ApexPost.Admin.Security;
using ApexPost.Admin.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.Admin.Tests.Host;

/// <summary>
/// B1 end to end, in memory: the panel with its real pipeline, cookie, antiforgery and generated API client, and the
/// API replaced by <see cref="StubApi"/>. An admin signs in, comes back to the page they asked for, sees data fetched
/// with their own token, signs out, and is sent back to sign in when the session expires or the API refuses the token.
/// </summary>
public sealed partial class AdminPanelTests : IAsyncLifetime
{
    private const string WrongPassword = "a-wrong-password-for-the-tests";
    private readonly AdminHost _host = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Theory]
    [InlineData("/", "/login")]
    [InlineData("/?tab=1", "/login?returnUrl=%2F%3Ftab%3D1")]
    public async Task A_visitor_who_is_not_signed_in_is_sent_to_sign_in_with_the_way_back(string path, string expected)
    {
        using var browser = _host.CreateBrowser();

        using var response = await browser.GetAsync(path);

        Assert.Equal((HttpStatusCode.Redirect, expected), (response.StatusCode, Location(response)));
        Assert.Empty(_host.Api.Requests);
    }

    [Fact]
    public async Task The_sign_in_page_is_open_to_all_and_cannot_be_framed_or_sniffed()
    {
        using var browser = _host.CreateBrowser();

        using var response = await browser.GetAsync("/login");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("autocomplete=\"current-password\"", page, StringComparison.Ordinal);
        Assert.Matches(AntiforgeryField(), page);
    }

    [Fact]
    public async Task An_admin_signs_in_returns_to_the_page_asked_for_and_the_api_gets_their_token()
    {
        using var browser = _host.CreateBrowser();

        using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword, returnUrl: "/?tab=1");

        Assert.Equal((HttpStatusCode.Redirect, "/?tab=1"), (signedIn.StatusCode, Location(signedIn)));
        var cookie = Assert.Single(SetCookies(signedIn), header => header.StartsWith(AdminAuthentication.CookieName + "=", StringComparison.Ordinal));
        var attributes = cookie.ToLowerInvariant();
        Assert.Contains("; secure", attributes, StringComparison.Ordinal);
        Assert.Contains("; httponly", attributes, StringComparison.Ordinal);
        Assert.Contains("; samesite=strict", attributes, StringComparison.Ordinal);
        Assert.Contains("; path=/", attributes, StringComparison.Ordinal);
        Assert.DoesNotContain("domain=", attributes, StringComparison.Ordinal);
        // A browser-session cookie: the hour is kept inside the encrypted ticket (see the expiry test), so a browser
        // left open still sends it afterwards and hears "Your session has expired". The JWT is in it encrypted only.
        Assert.DoesNotContain("expires=", attributes, StringComparison.Ordinal);
        Assert.DoesNotContain("max-age=", attributes, StringComparison.Ordinal);
        var token = Assert.Single(_host.Api.IssuedTokens);
        Assert.DoesNotContain(token.Split('.')[1], cookie, StringComparison.Ordinal);

        using var home = await browser.GetAsync("/?tab=1");

        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        var page = await home.Content.ReadAsStringAsync();
        Assert.Contains($"id=\"count-total\">{StubApi.ShipmentCount}<", page, StringComparison.Ordinal);
        Assert.Contains("Signed in as <strong>back.office.test</strong>", page, StringComparison.Ordinal);
        Assert.DoesNotContain(token, page, StringComparison.Ordinal);
        // The dashboard asks for the total and for each of the six statuses, every time with the admin's own token.
        var listed = _host.Api.Requests.Where(request => request.Uri.AbsolutePath == "/api/v2/shipments").ToList();
        Assert.Equal(7, listed.Count);
        Assert.All(listed, request => Assert.Equal("Bearer " + token, request.Authorization));
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_user_get_the_same_answer_and_no_session()
    {
        using var browser = _host.CreateBrowser();

        using var wrongPassword = await SignInAsync(browser, TestTokens.AdminUserName, WrongPassword);
        using var unknownUser = await SignInAsync(browser, "nobody.test", WrongPassword);

        foreach (var refused in new[] { wrongPassword, unknownUser })
        {
            Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
            Assert.DoesNotContain(SetCookies(refused), header => header.StartsWith(AdminAuthentication.CookieName, StringComparison.Ordinal));
            var page = await refused.Content.ReadAsStringAsync();
            Assert.Equal(AdminSignIn.Refused, Alert(page));
            // The password is not sent back in the page.
            Assert.DoesNotContain(WrongPassword, page, StringComparison.Ordinal);
        }

        using var home = await browser.GetAsync("/");
        Assert.Equal((HttpStatusCode.Redirect, "/login"), (home.StatusCode, Location(home)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_password_is_never_sent_back_whether_the_sign_in_succeeds_or_not(bool rightPassword)
    {
        // SF-22 (Burp, S10): NavigateTo ends the response without throwing (BlazorDisableThrowNavigationException), so
        // the 302 after a successful sign-in carried the page as rendered from the posted form, with value="<the
        // password>" in its password field. A browser never shows that body, but a proxy or a log of answers keeps it.
        var password = rightPassword ? StubApi.AdminPassword : WrongPassword;
        using var browser = _host.CreateBrowser();

        using var answer = await SignInAsync(browser, TestTokens.AdminUserName, password);

        Assert.Equal(rightPassword ? HttpStatusCode.Redirect : HttpStatusCode.OK, answer.StatusCode);
        var body = await answer.Content.ReadAsStringAsync();
        Assert.DoesNotContain(password, body, StringComparison.Ordinal);
        Assert.DoesNotMatch(FilledPasswordField(), body);
    }

    [Theory]
    [InlineData("rate limited", AdminSignIn.TooManyAttempts)]
    [InlineData("api unreachable", AdminSignIn.ApiUnavailable)]
    [InlineData("courier account", AdminSignIn.NotAnAdmin)]
    public async Task A_sign_in_the_api_does_not_grant_shows_its_message_and_starts_no_session(string situation, string message)
    {
        switch (situation)
        {
            case "rate limited": _host.Api.RateLimited = true; break;
            case "api unreachable": _host.Api.Unreachable = true; break;
            default: _host.Api.Roles = ["Courier"]; break;
        }

        using var browser = _host.CreateBrowser();
        using var response = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(message, Alert(await response.Content.ReadAsStringAsync()));
        Assert.DoesNotContain(SetCookies(response), header => header.StartsWith(AdminAuthentication.CookieName, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    public async Task A_return_url_to_another_site_is_not_followed(string returnUrl)
    {
        using var browser = _host.CreateBrowser();

        using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword, returnUrl);

        Assert.Equal((HttpStatusCode.Redirect, "/"), (signedIn.StatusCode, Location(signedIn)));
    }

    [Fact]
    public async Task After_an_hour_the_session_expires_and_the_sign_in_page_says_so()
    {
        using var browser = _host.CreateBrowser();
        using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        _host.Clock.Advance(TimeSpan.FromMinutes(59));
        using var stillIn = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, stillIn.StatusCode);

        _host.Clock.Advance(TimeSpan.FromMinutes(2));
        using var expired = await browser.GetAsync("/?tab=1");

        Assert.Equal((HttpStatusCode.Redirect, "/login?returnUrl=%2F%3Ftab%3D1&expired=true"), (expired.StatusCode, Location(expired)));
        Assert.Contains(SetCookies(expired), header => IsDeleted(header));
        using var login = await browser.GetAsync(Location(expired));
        Assert.Contains("Your session has expired. Sign in again to continue.", await login.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        // The stale cookie is gone, so the next visit is a plain sign-in.
        using var again = await browser.GetAsync("/");
        Assert.Equal("/login", Location(again));
    }

    [Fact]
    public async Task A_cookie_that_does_not_decrypt_is_treated_as_an_expired_session()
    {
        using var browser = _host.CreateBrowser();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("Cookie", AdminAuthentication.CookieName + "=forged-value");

        using var response = await browser.SendAsync(request);

        Assert.Equal((HttpStatusCode.Redirect, "/login?expired=true"), (response.StatusCode, Location(response)));
        Assert.Empty(_host.Api.Requests);
    }

    [Fact]
    public async Task When_the_api_refuses_the_token_the_admin_is_signed_out_and_sent_back_to_sign_in()
    {
        using var browser = _host.CreateBrowser();
        using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword);
        _host.Api.RefuseTokens = true;

        using var home = await browser.GetAsync("/?tab=1");

        Assert.Equal((HttpStatusCode.Redirect, "/session-expired?returnUrl=%2F%3Ftab%3D1"), (home.StatusCode, Location(home)));
        using var expired = await browser.GetAsync(Location(home));
        Assert.Equal((HttpStatusCode.Redirect, "/login?returnUrl=%2F%3Ftab%3D1&expired=true"), (expired.StatusCode, Location(expired)));
        Assert.Contains(SetCookies(expired), header => IsDeleted(header));
        using var again = await browser.GetAsync("/");
        Assert.Equal("/login", Location(again));
    }

    [Theory]
    [InlineData("/shipments", "/login?returnUrl=%2Fshipments")]
    [InlineData("/shipments?status=Delivered", "/login?returnUrl=%2Fshipments%3Fstatus%3DDelivered")]
    [InlineData("/shipments/new", "/login?returnUrl=%2Fshipments%2Fnew")]
    [InlineData("/shipments/APX-24000001", "/login?returnUrl=%2Fshipments%2FAPX-24000001")]
    [InlineData("/shipments/APX-24000001/edit", "/login?returnUrl=%2Fshipments%2FAPX-24000001%2Fedit")]
    public async Task Every_admin_page_sends_an_anonymous_visitor_to_sign_in_without_calling_the_api(string path, string expected)
    {
        using var browser = _host.CreateBrowser();

        using var response = await browser.GetAsync(path);

        Assert.Equal((HttpStatusCode.Redirect, expected), (response.StatusCode, Location(response)));
        Assert.Empty(_host.Api.Requests);
    }

    [Fact]
    public async Task A_failed_sign_in_after_signing_out_shows_only_the_error()
    {
        using var browser = _host.CreateBrowser();
        const string path = "/login?signedOut=true";
        var token = AntiforgeryField().Match(await browser.GetStringAsync(path)).Groups[1].Value;

        using var refused = await browser.PostAsync(path, new FormUrlEncodedContent([
            new("_handler", "login"), new("__RequestVerificationToken", token), new("Input.UserName", TestTokens.AdminUserName), new("Input.Password", WrongPassword)]));

        var page = await refused.Content.ReadAsStringAsync();
        Assert.Equal(AdminSignIn.Refused, Alert(page));
        Assert.DoesNotContain("You have signed out.", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/login", false)]
    [InlineData("/", true)]
    public async Task Every_page_sends_the_strict_policy_and_has_no_inline_script_for_it_to_block(string path, bool signIn)
    {
        // SF-21 (Burp, S10): the panel used to send only frame-ancestors 'self', so an injected script would have run.
        using var browser = _host.CreateBrowser();
        if (signIn)
        {
            using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword, returnUrl: path);
        }

        using var response = await browser.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AdminContentSecurityPolicy.Value, Header(response, "Content-Security-Policy"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.False(response.Headers.Contains("Server"));
        var page = await response.Content.ReadAsStringAsync();
        Assert.DoesNotMatch(InlineScript(), page);
        Assert.DoesNotMatch(InlineHandler(), page);
    }

    [Fact]
    public void Kestrel_sends_no_server_header() =>
        Assert.False(_host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>>().Value.AddServerHeader);

    [GeneratedRegex(@"<script(?![^>]*\ssrc=)[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex InlineScript();

    [GeneratedRegex(@"<[^>]+\son[a-z]+\s*=", RegexOptions.IgnoreCase)]
    private static partial Regex InlineHandler();

    [Fact]
    public async Task An_address_the_panel_has_no_page_for_answers_404_with_a_way_to_the_dashboard()
    {
        using var browser = _host.CreateBrowser();
        using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword, returnUrl: "/");

        using var response = await browser.GetAsync("/no-such-page");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Page not found</h1>", page, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/\">go to the dashboard</a>", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_session_expired_link_only_leads_back_to_this_site()
    {
        using var browser = _host.CreateBrowser();

        using var response = await browser.GetAsync("/session-expired?returnUrl=" + Uri.EscapeDataString("https://evil.example/"));

        Assert.Equal((HttpStatusCode.Redirect, "/login?expired=true"), (response.StatusCode, Location(response)));
    }

    [Fact]
    public async Task Signing_out_needs_the_pages_antiforgery_token_and_ends_the_session()
    {
        using var browser = _host.CreateBrowser();
        using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword);
        var token = AntiforgeryField().Match(await browser.GetStringAsync("/")).Groups[1].Value;

        using var forged = await browser.PostAsync("/logout", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var stillIn = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, stillIn.StatusCode);

        using var signedOut = await browser.PostAsync("/logout", new FormUrlEncodedContent([new("__RequestVerificationToken", token)]));

        Assert.Equal((HttpStatusCode.Redirect, "/login?signedOut=true"), (signedOut.StatusCode, Location(signedOut)));
        Assert.Contains(SetCookies(signedOut), header => IsDeleted(header));
        using var login = await browser.GetAsync(Location(signedOut));
        Assert.Contains("You have signed out.", await login.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var home = await browser.GetAsync("/");
        Assert.Equal("/login", Location(home));
    }

    [Fact]
    public async Task No_password_token_or_cookie_reaches_the_logs_and_requests_name_the_admin()
    {
        using var browser = _host.CreateBrowser();
        using var refused = await SignInAsync(browser, TestTokens.AdminUserName, WrongPassword);
        using var signedIn = await SignInAsync(browser, TestTokens.AdminUserName, StubApi.AdminPassword);
        var cookie = Assert.Single(SetCookies(signedIn), header => header.StartsWith(AdminAuthentication.CookieName + "=", StringComparison.Ordinal)).Split(';')[0].Split('=', 2)[1];
        using var home = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);

        var events = _host.Logs.Events;
        Assert.Contains(events, logged => logged.Properties.TryGetValue("AdminUserName", out var name) && name.ToString() == "\"back.office.test\"");
        string[] secrets = [StubApi.AdminPassword, WrongPassword, Assert.Single(_host.Api.IssuedTokens), cookie];
        Assert.All(events, logged => Assert.All(secrets, secret => Assert.DoesNotContain(secret, TestLogSink.Written(logged), StringComparison.Ordinal)));
    }

    // GET the sign-in page, then post its form as a browser would, with the antiforgery token and the form's name.
    private static async Task<HttpResponseMessage> SignInAsync(HttpClient browser, string userName, string password, string? returnUrl = null)
    {
        var path = returnUrl is null ? "/login" : "/login?returnUrl=" + Uri.EscapeDataString(returnUrl);
        var page = await browser.GetStringAsync(path);
        var token = AntiforgeryField().Match(page).Groups[1].Value;
        Assert.NotEmpty(token);
        return await browser.PostAsync(path, new FormUrlEncodedContent([
            new("_handler", "login"), new("__RequestVerificationToken", token), new("Input.UserName", userName), new("Input.Password", password)]));
    }

    // Where a redirect leads, as a path when it stays on this site (a page's NavigateTo gives an absolute URL to the
    // same site); a redirect to any other site keeps its full URL, so it can never pass for a local one.
    private static string Location(HttpResponseMessage response) => response.Headers.Location switch
    {
        null => string.Empty,
        { IsAbsoluteUri: true } absolute when absolute.GetLeftPart(UriPartial.Authority) == "https://localhost" => absolute.PathAndQuery,
        var location => location.OriginalString,
    };

    private static string Header(HttpResponseMessage response, string name) => string.Join(",", response.Headers.GetValues(name));

    private static IEnumerable<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];

    private static bool IsDeleted(string setCookie) =>
        setCookie.StartsWith(AdminAuthentication.CookieName + "=;", StringComparison.Ordinal) && setCookie.Contains("1970", StringComparison.Ordinal);

    private static string Alert(string page) => WebUtility.HtmlDecode(AlertText().Match(page).Groups[1].Value);

    [GeneratedRegex("<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    [GeneratedRegex("<div class=\"alert alert-danger\" role=\"alert\">([^<]*)</div>")]
    private static partial Regex AlertText();

    // A password field with any value written into it.
    [GeneratedRegex("<input[^>]*type=\"password\"[^>]*\\svalue=\"[^\"]+\"", RegexOptions.IgnoreCase)]
    private static partial Regex FilledPasswordField();
}

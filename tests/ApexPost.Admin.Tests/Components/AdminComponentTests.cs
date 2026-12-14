using System.Security.Claims;
using ApexPost.Admin.Components;
using ApexPost.Admin.Components.Pages;
using ApexPost.Admin.Security;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace ApexPost.Admin.Tests.Components;

/// <summary>
/// The panel's components with bUnit: who reaches a page (AuthorizeRouteView), where a visitor who is not signed in
/// is sent, and what a page does when the API refuses the admin's token while it is open.
/// </summary>
public sealed class AdminComponentTests : BunitContext
{
    private static readonly DateTimeOffset Expires = new(2026, 12, 14, 15, 30, 0, TimeSpan.Zero);
    private readonly Mock<IApexPostClient> _api = new(MockBehavior.Strict);

    public AdminComponentTests()
    {
        // FocusOnNavigate moves the focus with a script call.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(_api.Object);
        // bUnit follows the redirect inside the router, so the sign-in page renders too.
        Services.AddSingleton(new AdminSignIn(_api.Object, Microsoft.Extensions.Logging.Abstractions.NullLogger<AdminSignIn>.Instance));
        Services.AddSingleton<AntiforgeryStateProvider>(new TestAntiforgery());
    }

    private BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    [Fact]
    public void A_visitor_who_is_not_signed_in_is_sent_to_the_sign_in_page_with_the_way_back()
    {
        AddAuthorization().SetNotAuthorized();
        Navigation.NavigateTo("/shipments?page=2");

        Render<RedirectToLogin>();

        Assert.Equal(("/login?returnUrl=%2Fshipments%3Fpage%3D2", true), LastVisit());
    }

    [Fact]
    public void The_router_sends_an_anonymous_visitor_of_the_home_page_to_sign_in()
    {
        AddAuthorization().SetNotAuthorized();

        Render<Routes>();

        Assert.Equal(("/login", true), LastVisit());
        _api.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_signed_in_account_without_the_admin_role_is_told_it_is_not_allowed()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("courier.test");
        authorization.SetRoles("Courier");

        var page = Render<Routes>();

        Assert.Contains("not allowed to use the admin panel", page.Markup, StringComparison.Ordinal);
        Assert.Empty(Navigation.History);
        _api.VerifyNoOtherCalls();
    }

    [Fact]
    public void An_admin_sees_the_home_page_with_the_shipment_count_and_a_sign_out_form()
    {
        SignInAdmin();
        ShipmentsAnswer().ReturnsAsync(new PagedResponseOfShipmentResponse { TotalCount = 42, Page = 1, PageSize = 1, TotalPages = 42 });

        var page = Render<Routes>();

        page.WaitForAssertion(() => Assert.Equal("42", page.Find("#shipment-count").TextContent));
        Assert.Contains("Signed in as <strong>back.office.test</strong>", page.Markup, StringComparison.Ordinal);
        Assert.Contains("15:30", page.Markup, StringComparison.Ordinal);
        var signOut = page.Find("form[action='/logout']");
        Assert.Equal("post", signOut.GetAttribute("method"));
        Assert.NotNull(signOut.QuerySelector("input[name='__RequestVerificationToken']"));
    }

    [Fact]
    public void A_401_from_the_api_ends_the_session_and_comes_back_to_the_same_page()
    {
        SignInAdmin();
        Navigation.NavigateTo("/?tab=1");
        ShipmentsAnswer().ThrowsAsync(new ApexPostApiException("Unauthorized", 401, null, new Dictionary<string, IEnumerable<string>>(), null));

        var page = Render<Home>();

        page.WaitForAssertion(() => Assert.Equal(("/session-expired?returnUrl=%2F%3Ftab%3D1", true), LastVisit()));
        Assert.Empty(page.FindAll("#shipment-count"));
    }

    [Fact]
    public void Any_other_api_error_is_not_mistaken_for_an_expired_session()
    {
        SignInAdmin();
        ShipmentsAnswer().ThrowsAsync(new ApexPostApiException("Forbidden", 403, null, new Dictionary<string, IEnumerable<string>>(), null));

        var error = Assert.Throws<ApexPostApiException>(() => Render<Home>());

        Assert.Equal(403, error.StatusCode);
        Assert.DoesNotContain(Navigation.History, visit => visit.Uri.Contains("session-expired", StringComparison.Ordinal));
    }

    private void SignInAdmin()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("back.office.test");
        authorization.SetRoles(AdminClaims.AdminRole);
        authorization.SetClaims(new Claim(AdminClaims.ExpiresClaim, Expires.ToString("O", System.Globalization.CultureInfo.InvariantCulture)));
    }

    private Moq.Language.Flow.ISetup<IApexPostClient, Task<PagedResponseOfShipmentResponse>> ShipmentsAnswer() =>
        _api.Setup(api => api.ListShipmentsAsync(1, 1, null, null, It.IsAny<CancellationToken>()));

    // The last place the page sent the browser, relative to the site, and whether it was a full page load.
    private (string Uri, bool ForceLoad) LastVisit()
    {
        var visit = Navigation.History.First();
        return ("/" + Navigation.ToBaseRelativePath(Navigation.ToAbsoluteUri(visit.Uri).AbsoluteUri), visit.Options.ForceLoad);
    }

    private sealed class TestAntiforgery : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => new("test-antiforgery-token", "__RequestVerificationToken");
    }
}

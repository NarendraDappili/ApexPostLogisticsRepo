using ApexPost.Admin.Components;
using ApexPost.Admin.Security;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace ApexPost.Admin.Tests.Components;

/// <summary>
/// Who reaches a page (AuthorizeRouteView) and where a visitor who is not signed in is sent. What each page does with
/// the API is in ShipmentPagesTests.
/// </summary>
public sealed class AdminComponentTests : AdminPageContext
{
    // bUnit follows the redirect inside the router, so the sign-in page renders too.
    public AdminComponentTests() =>
        Services.AddSingleton(new AdminSignIn(Api.Object, Microsoft.Extensions.Logging.Abstractions.NullLogger<AdminSignIn>.Instance));

    [Fact]
    public void A_visitor_who_is_not_signed_in_is_sent_to_the_sign_in_page_with_the_way_back()
    {
        AddAuthorization().SetNotAuthorized();
        Navigation.NavigateTo("/shipments?page=2");

        Render<RedirectToLogin>();

        Assert.Equal(("/login?returnUrl=%2Fshipments%3Fpage%3D2", true), LastVisit());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/shipments")]
    [InlineData("/shipments/new")]
    [InlineData("/shipments/APX-24000001")]
    [InlineData("/shipments/APX-24000001/edit")]
    public void The_router_sends_an_anonymous_visitor_of_any_admin_page_to_sign_in(string path)
    {
        AddAuthorization().SetNotAuthorized();
        Navigation.NavigateTo(path);

        Render<Routes>();

        Assert.Equal(ReturnUrls.LoginFor(path), Navigation.History.Select(visit => "/" + Navigation.ToBaseRelativePath(Navigation.ToAbsoluteUri(visit.Uri).AbsoluteUri)).Last(visit => visit.StartsWith("/login", StringComparison.Ordinal)));
        Api.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_signed_in_account_without_the_admin_role_is_told_it_is_not_allowed()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("courier.test");
        authorization.SetRoles("Courier");
        Navigation.NavigateTo("/shipments");

        var page = Render<Routes>();

        Assert.Contains("not allowed to use the admin panel", page.Markup, StringComparison.Ordinal);
        Api.VerifyNoOtherCalls();
    }

    [Fact]
    public void An_admin_sees_the_dashboard_with_their_name_the_session_end_and_a_sign_out_form()
    {
        SignInAdmin();
        Api.Setup(api => api.ListShipmentsAsync(1, 1, It.IsAny<TrackingStatus?>(), null, It.IsAny<CancellationToken>())).ReturnsAsync(ApiAnswers.Page(42));

        var page = Render<Routes>();

        page.WaitForAssertion(() => Assert.Equal("42", page.Find("#count-total").TextContent));
        Assert.Contains("Signed in as <strong>back.office.test</strong>", page.Markup, StringComparison.Ordinal);
        Assert.Contains("15:30", page.Markup, StringComparison.Ordinal);
        var signOut = page.Find("form[action='/logout']");
        Assert.Equal("post", signOut.GetAttribute("method"));
        Assert.NotNull(signOut.QuerySelector("input[name='__RequestVerificationToken']"));
    }
}

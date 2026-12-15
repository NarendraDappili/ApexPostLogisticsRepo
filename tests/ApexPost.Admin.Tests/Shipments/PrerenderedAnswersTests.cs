using ApexPost.Admin.Components.Pages;
using ApexPost.Admin.Components.Pages.Shipments;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;
using Bunit;
using Moq;

namespace ApexPost.Admin.Tests.Shipments;

/// <summary>
/// DEBUGGING-LOG.md investigation 2: an interactive page opened by its address renders twice (the prerender, then
/// the circuit), and each render read the page's data from the API, so the dashboard sent 14 list requests instead
/// of 7. Each test here plays one half: a page given what its prerender read asks the API for nothing (the strict
/// mock fails any call), and a page that read from the API passes the answer on.
/// </summary>
public sealed class PrerenderedAnswersTests : AdminPageContext
{
    public PrerenderedAnswersTests() => SignInAdmin();

    [Fact]
    public void The_dashboard_shows_the_counts_its_prerender_read_without_asking_the_api_again()
    {
        PrerenderedAnswers.Persist(Home.CountsKey, new Home.DashboardCounts(12, Enum.GetValues<TrackingStatus>().ToDictionary(status => status, status => (int)status + 1)));

        var page = Render<Home>();

        page.WaitForAssertion(() => Assert.Equal("12", page.Find("#count-total").TextContent));
        Assert.Equal("5", page.Find("#count-Delivered").TextContent);
        Api.VerifyNoOtherCalls();
    }

    [Fact]
    public void The_dashboard_passes_on_the_counts_it_read_once()
    {
        Api.Setup(api => api.ListShipmentsAsync(1, 1, It.IsAny<TrackingStatus?>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync((int? _, int? _, TrackingStatus? status, string? _, CancellationToken _) => ApiAnswers.Page(status is { } counted ? (int)counted + 1 : 12));

        var page = Render<Home>();
        page.WaitForAssertion(() => Assert.Equal("12", page.Find("#count-total").TextContent));
        PrerenderedAnswers.TriggerOnPersisting();

        Assert.True(PrerenderedAnswers.TryTake<Home.DashboardCounts>(Home.CountsKey, out var passed));
        Assert.Equal((12, 5, 6), (passed!.Total, passed.ByStatus[TrackingStatus.Delivered], passed.ByStatus.Count));
        Api.Verify(api => api.ListShipmentsAsync(1, 1, It.IsAny<TrackingStatus?>(), null, It.IsAny<CancellationToken>()), Times.Exactly(7));
    }

    [Fact]
    public void A_failed_read_is_not_passed_on_so_the_interactive_render_asks_again()
    {
        Api.Setup(api => api.ListShipmentsAsync(It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<TrackingStatus?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("No connection could be made"));

        var page = Render<Home>();
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[role=alert]")));
        PrerenderedAnswers.TriggerOnPersisting();

        Assert.False(PrerenderedAnswers.TryTake<Home.DashboardCounts>(Home.CountsKey, out _));
    }

    [Fact]
    public void A_shipment_and_its_scans_read_by_the_prerender_are_not_read_again()
    {
        PrerenderedAnswers.Persist("shipment:APX-24000001", ApiAnswers.Shipment("APX-24000001", TrackingStatus.PickedUp));
        PrerenderedAnswers.Persist("scans:APX-24000001", new List<ScanResponse> { ApiAnswers.Scan(TrackingScanType.Pickup, "Portside depot", 30) });

        var page = Render<ShipmentDetails>(parameters => parameters.Add(details => details.TrackingNumber, "APX-24000001"));

        page.WaitForAssertion(() => Assert.Contains("Portside depot", page.Markup, StringComparison.Ordinal));
        Api.VerifyNoOtherCalls();
    }

    [Fact]
    public void The_edit_form_filled_by_the_prerender_is_not_read_again()
    {
        PrerenderedAnswers.Persist("shipment:APX-24000001", ApiAnswers.Shipment("APX-24000001", city: "Hillcrest"));

        var page = Render<ShipmentEdit>(parameters => parameters.Add(edit => edit.TrackingNumber, "APX-24000001"));

        page.WaitForAssertion(() => Assert.Equal("Hillcrest", page.Find("#city").GetAttribute("value")));
        Api.VerifyNoOtherCalls();
    }

    [Fact]
    public void The_list_page_read_by_the_prerender_is_not_read_again()
    {
        PrerenderedAnswers.Persist("shipments:1::", ApiAnswers.Page(1, ApiAnswers.Shipment("APX-24000001")));

        var page = Render<ShipmentList>();

        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr[aria-rowindex]")));
        Api.VerifyNoOtherCalls();
    }
}

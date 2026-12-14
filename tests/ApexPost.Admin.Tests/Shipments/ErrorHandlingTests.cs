using ApexPost.Admin.Api;
using ApexPost.Admin.Components.Pages;
using ApexPost.Admin.Components.Pages.Shipments;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;
using Bunit;
using Moq;

namespace ApexPost.Admin.Tests.Shipments;

/// <summary>
/// B3: what each page does after the API refuses or fails. A shipment that cannot be opened (403, 404) gets a page of
/// its own; a 409 offers to reload; an API that is down or failing offers "Try again"; a 401 in the middle of an
/// action ends the session and comes back. A refusal is never offered "Try again": it would only be refused again.
/// </summary>
public sealed class ErrorHandlingTests : AdminPageContext
{
    private const string Shipment = "APX-24000001";

    public ErrorHandlingTests() => SignInAdmin();

    // ---- A shipment that cannot be opened ----

    [Fact]
    public void A_shipment_the_account_may_not_open_shows_not_allowed_on_its_details_page()
    {
        Api.Setup(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>())).ThrowsAsync(ApiAnswers.Problem(403, "This token may not read shipments."));

        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));

        page.WaitForAssertion(() => Assert.Equal("Not allowed", page.Find("h1").TextContent));
        Assert.Equal("403", page.Find("#load-problem").GetAttribute("data-status"));
        Assert.Contains(ApiError.Forbidden, page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Contains(ApiAnswers.TraceId, page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal("/shipments", page.Find("#load-problem a").GetAttribute("href"));
        Assert.Empty(page.FindAll("#shipment-details"));
        Assert.Empty(page.FindAll("#retry"));
    }

    [Fact]
    public void A_shipment_the_account_may_not_open_shows_not_allowed_and_no_form_on_its_edit_page()
    {
        Api.Setup(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>())).ThrowsAsync(ApiAnswers.Problem(403, "This token may not read shipments."));

        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));

        page.WaitForAssertion(() => Assert.Equal("Not allowed", page.Find("h1").TextContent));
        Assert.Empty(page.FindAll("form#shipment-form"));
    }

    [Fact]
    public void A_missing_shipment_says_so_with_a_way_back_and_no_try_again()
    {
        Api.Setup(api => api.GetShipmentAsync("APX-24009999", It.IsAny<CancellationToken>())).ThrowsAsync(ApiAnswers.Problem(404, "No shipment has the tracking number APX-24009999."));

        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24009999"));

        page.WaitForAssertion(() => Assert.Equal("Shipment not found", page.Find("h1").TextContent));
        Assert.Equal("404", page.Find("#load-problem").GetAttribute("data-status"));
        Assert.Contains("may have been deleted", page.Find("#load-problem").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("#retry"));
    }

    [Fact]
    public void A_shipment_that_could_not_be_loaded_loads_again_on_try_again()
    {
        Api.SetupSequence(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("No connection could be made"))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.InTransit));
        Api.Setup(api => api.GetScanHistoryAsync(Shipment, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));
        page.WaitForAssertion(() => Assert.Equal("network", page.Find("[role=alert]").GetAttribute("data-status")));
        Assert.Contains(ApiError.UnreachableDetail, page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        page.Find("#retry").Click();

        page.WaitForAssertion(() => Assert.Equal("Ama Mensah", page.Find("#recipient-name").TextContent));
        Assert.Empty(page.FindAll("[role=alert]"));
        Api.Verify(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    // ---- 409: the shipment changed meanwhile ----

    [Fact]
    public void A_save_refused_with_409_offers_to_reload_and_a_now_final_shipment_has_no_form()
    {
        Api.SetupSequence(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.OutForDelivery))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.Delivered));
        Api.Setup(api => api.UpdateShipmentAsync(Shipment, It.IsAny<UpdateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Problem(409, "The shipment is Delivered and can no longer be edited."));
        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form#shipment-form")));

        page.Find("form#shipment-form").Submit();
        page.WaitForAssertion(() => Assert.Contains("Your changes were not saved.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("#retry"));
        page.Find("#reload").Click();

        page.WaitForAssertion(() => Assert.Contains("delivered, which is final", page.Find("#final-status").TextContent, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("form#shipment-form"));
        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Empty(Navigation.History);
    }

    [Fact]
    public void Reloading_after_a_409_replaces_what_was_typed_with_the_shipment_as_it_is_now()
    {
        Api.SetupSequence(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.InTransit))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.InTransit, city: "Hillcrest"));
        Api.Setup(api => api.UpdateShipmentAsync(Shipment, It.IsAny<UpdateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Problem(409, "The shipment was changed by another request."));
        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form#shipment-form")));
        page.Find("#city").Change("Lakeview");
        page.Find("form#shipment-form").Submit();
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("#reload")));

        page.Find("#reload").Click();

        page.WaitForAssertion(() => Assert.Equal("Hillcrest", page.Find("#city").GetAttribute("value")));
        Assert.Contains("as it is in the API", page.Find("#reloaded").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Theory]
    [InlineData(TrackingStatus.Delivered)]
    [InlineData(TrackingStatus.Failed)]
    public void Opening_the_edit_page_of_a_final_shipment_explains_and_shows_no_form(TrackingStatus status)
    {
        Api.Setup(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>())).ReturnsAsync(ApiAnswers.Shipment(status: status));

        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));

        page.WaitForAssertion(() => Assert.Contains("which is final", page.Find("#final-status").TextContent, StringComparison.Ordinal));
        Assert.Equal($"/shipments/{Shipment}", page.Find("#final-status a").GetAttribute("href"));
        Assert.Empty(page.FindAll("form#shipment-form"));
    }

    [Fact]
    public void A_delete_refused_with_409_says_nothing_was_deleted()
    {
        Api.SetupSequence(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.Created))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.PickedUp));
        Api.Setup(api => api.GetScanHistoryAsync(Shipment, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Api.Setup(api => api.DeleteShipmentAsync(Shipment, It.IsAny<CancellationToken>())).ThrowsAsync(ApiAnswers.Problem(409, "The shipment is no longer in Created status."));
        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));
        page.WaitForAssertion(() => Assert.False(page.Find("#delete").HasAttribute("disabled")));

        page.Find("#delete").Click();
        page.Find("#confirm-ok").Click();

        page.WaitForAssertion(() => Assert.Contains("Nothing was deleted.", page.Find("#reloaded").TextContent, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("#retry"));
    }

    [Fact]
    public void A_tracking_number_in_use_links_to_the_shipment_that_has_it()
    {
        Api.Setup(api => api.CreateShipmentAsync(It.IsAny<CreateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Problem(409, "A shipment with the tracking number APX-24000009 already exists."));
        var page = Render<ShipmentCreate>();
        FillIn(page, " apx-24000009 ");

        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("/shipments/APX-24000009", page.Find("#open-existing").GetAttribute("href")));
        Assert.Contains("Nothing was created.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_refused_form_offers_neither_try_again_nor_a_link()
    {
        Api.Setup(api => api.CreateShipmentAsync(It.IsAny<CreateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Invalid(("recipientPhone", "recipientPhone must have 7 to 15 digits.")));
        var page = Render<ShipmentCreate>();
        FillIn(page, "APX-24000009");

        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("400", page.Find("[role=alert]").GetAttribute("data-status")));
        Assert.Empty(page.FindAll("#retry"));
        Assert.Empty(page.FindAll("#open-existing"));
    }

    // ---- The API down or failing ----

    [Fact]
    public void The_dashboard_loads_again_on_try_again_once_the_api_is_back()
    {
        var down = true;
        Api.Setup(api => api.ListShipmentsAsync(It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<TrackingStatus?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns(() => down ? Task.FromException<PagedResponseOfShipmentResponse>(new HttpRequestException("No connection could be made")) : Task.FromResult(ApiAnswers.Page(3)));
        var page = Render<Home>();
        page.WaitForAssertion(() => Assert.Contains(ApiError.Unreachable, page.Find("[role=alert]").TextContent, StringComparison.Ordinal));

        down = false;
        page.Find("#retry").Click();

        page.WaitForAssertion(() => Assert.Equal("3", page.Find("#count-total").TextContent));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public void The_list_asks_for_the_page_again_on_try_again_after_a_server_error()
    {
        var failing = true;
        Api.Setup(api => api.ListShipmentsAsync(1, 20, null, null, It.IsAny<CancellationToken>()))
            .Returns(() => failing
                ? Task.FromException<PagedResponseOfShipmentResponse>(ApiAnswers.Problem(503, "Service unavailable"))
                : Task.FromResult(ApiAnswers.Page(1, ApiAnswers.Shipment())));
        var page = Render<ShipmentList>();
        page.WaitForAssertion(() => Assert.Equal("503", page.Find("[role=alert]").GetAttribute("data-status")));

        failing = false;
        page.Find("#retry").Click();

        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr[aria-rowindex]")));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    // ---- 401 in the middle of an action ----

    [Fact]
    public void A_401_on_save_ends_the_session_and_comes_back_to_the_edit_page()
    {
        Navigation.NavigateTo($"/shipments/{Shipment}/edit");
        Api.Setup(api => api.GetShipmentAsync(Shipment, It.IsAny<CancellationToken>())).ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.InTransit));
        Api.Setup(api => api.UpdateShipmentAsync(Shipment, It.IsAny<UpdateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Problem(401, "The access token has expired."));
        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, Shipment));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form#shipment-form")));

        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Equal(("/session-expired?returnUrl=%2Fshipments%2FAPX-24000001%2Fedit", true), LastVisit()));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    private static void FillIn(IRenderedComponent<ShipmentCreate> page, string trackingNumber)
    {
        page.Find("#new-tracking-number").Change(trackingNumber);
        page.Find("#recipient-name").Change("Ama Mensah");
        page.Find("#recipient-phone").Change("+44 20 7946 0000");
        page.Find("#recipient-address").Change("12 Harbour Road");
        page.Find("#city").Change("Portside");
        page.Find("#weight").Change("2.5");
    }
}

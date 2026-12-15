using ApexPost.Admin.Api;
using ApexPost.Admin.Components.Pages;
using ApexPost.Admin.Components.Pages.Shipments;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;
using Bunit;
using Moq;

namespace ApexPost.Admin.Tests.Shipments;

/// <summary>
/// B2 and B3 with bUnit: each page calls the API through the typed client with the right arguments, shows what it
/// gets, and shows each refusal (400 per field, 403, 404, 409, 5xx, no network) in plain words.
/// </summary>
public sealed class ShipmentPagesTests : AdminPageContext
{
    public ShipmentPagesTests() => SignInAdmin();

    // ---- Dashboard ----

    [Fact]
    public void The_dashboard_counts_shipments_by_status_and_links_to_each_list()
    {
        List(1, 1, null, null).ReturnsAsync(ApiAnswers.Page(12));
        foreach (var status in Enum.GetValues<TrackingStatus>()) List(1, 1, status, null).ReturnsAsync(ApiAnswers.Page((int)status + 1));

        var page = Render<Home>();

        page.WaitForAssertion(() => Assert.Equal("12", page.Find("#count-total").TextContent));
        Assert.Equal("5", page.Find("#count-Delivered").TextContent);
        Assert.Equal("/shipments?status=OutForDelivery", page.Find("#count-OutForDelivery").Closest("a")!.GetAttribute("href"));
    }

    [Fact]
    public void A_dashboard_that_cannot_reach_the_api_says_so()
    {
        Api.Setup(api => api.ListShipmentsAsync(It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<TrackingStatus?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("No connection could be made"));

        var page = Render<Home>();

        page.WaitForAssertion(() => Assert.Contains(ApiError.Unreachable, page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("#count-total"));
    }

    [Fact]
    public void A_401_on_the_dashboard_ends_the_session_and_comes_back()
    {
        Navigation.NavigateTo("/?tab=1");
        Api.Setup(api => api.ListShipmentsAsync(It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<TrackingStatus?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Problem(401, "The access token has expired."));

        var page = Render<Home>();

        page.WaitForAssertion(() => Assert.Equal(("/session-expired?returnUrl=%2F%3Ftab%3D1", true), LastVisit()));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    // ---- List ----

    [Fact]
    public void The_list_shows_a_page_of_shipments_from_the_api()
    {
        List(1, 20, null, null).ReturnsAsync(ApiAnswers.Page(2, ApiAnswers.Shipment("APX-24000001"), ApiAnswers.Shipment("APX-24000002", TrackingStatus.InTransit, "Hillcrest")));

        var page = Render<ShipmentList>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr[aria-rowindex]").Count));
        Assert.Equal("/shipments/APX-24000002", page.FindAll("tbody tr[aria-rowindex]")[1].QuerySelector("a")!.GetAttribute("href"));
        Assert.Contains("In transit", page.FindAll("tbody tr[aria-rowindex]")[1].TextContent, StringComparison.Ordinal);
        Assert.Contains("Hillcrest", page.FindAll("tbody tr[aria-rowindex]")[1].TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_filters_in_the_address_go_to_the_api_and_stay_in_the_form()
    {
        List(1, 20, TrackingStatus.Delivered, "Portside").ReturnsAsync(ApiAnswers.Page(0));

        Navigation.NavigateTo("/shipments?status=delivered&city=%20%20Portside%20");

        var page = Render<ShipmentList>();

        page.WaitForAssertion(() => Assert.Equal("No shipments match these filters.", page.Find("#no-shipments").TextContent));
        Assert.Equal("Delivered", page.Find("#status-filter option[selected]").GetAttribute("value"));
        Assert.Equal("Portside", page.Find("#city-filter").GetAttribute("value"));
        Assert.Equal("get", page.Find("form#filters").GetAttribute("method"));
    }

    [Fact]
    public void An_unknown_status_in_the_address_is_ignored()
    {
        List(1, 20, null, null).ReturnsAsync(ApiAnswers.Page(0));

        Navigation.NavigateTo("/shipments?status=Lost");

        var page = Render<ShipmentList>();

        page.WaitForAssertion(() => Assert.Equal("No shipments yet.", page.Find("#no-shipments").TextContent));
    }

    [Fact]
    public void The_next_page_asks_the_api_for_page_two()
    {
        List(1, 20, null, null).ReturnsAsync(ApiAnswers.Page(45, ApiAnswers.Shipment("APX-24000001")));
        List(2, 20, null, null).ReturnsAsync(ApiAnswers.Page(45, ApiAnswers.Shipment("APX-24000021")));
        var page = Render<ShipmentList>();
        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr[aria-rowindex]")));

        page.Find("button[aria-label='Go to next page']").Click();

        page.WaitForAssertion(() => Assert.Contains("APX-24000021", page.Find("tbody").TextContent, StringComparison.Ordinal));
        Api.Verify(api => api.ListShipmentsAsync(2, 20, null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void A_server_error_on_the_list_shows_the_reference_and_no_detail()
    {
        List(1, 20, null, null).ThrowsAsync(ApiAnswers.Problem(500, "SqlException: Timeout expired"));

        var page = Render<ShipmentList>();

        page.WaitForAssertion(() => Assert.Contains(ApiError.ServerError, page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Contains(ApiAnswers.TraceId, page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("SqlException", page.Markup, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(" apx-24000007 ", "/shipments/APX-24000007")]
    [InlineData("APX-24000007", "/shipments/APX-24000007")]
    public void A_tracking_number_opens_its_shipment(string typed, string expected)
    {
        List(1, 20, null, null).ReturnsAsync(ApiAnswers.Page(0));
        var page = Render<ShipmentList>();

        page.Find("#tracking-number").Change(typed);
        page.Find("form#open-shipment").Submit();

        Assert.Equal((expected, false), LastVisit());
    }

    [Fact]
    public void A_mistyped_tracking_number_is_explained_without_calling_the_api()
    {
        List(1, 20, null, null).ReturnsAsync(ApiAnswers.Page(0));
        var page = Render<ShipmentList>();

        page.Find("#tracking-number").Change("24000007");
        page.Find("form#open-shipment").Submit();

        Assert.Equal("A tracking number is APX- followed by eight digits.", page.Find("#tracking-number-error").TextContent);
        Assert.Empty(Navigation.History);
    }

    [Fact]
    public void After_a_delete_the_list_says_which_shipment_went()
    {
        List(1, 20, null, null).ReturnsAsync(ApiAnswers.Page(0));

        Navigation.NavigateTo("/shipments?deleted=APX-24000003");

        var page = Render<ShipmentList>();

        Assert.Contains("Shipment APX-24000003 was deleted.", page.Find(".alert-success").TextContent, StringComparison.Ordinal);
    }

    // ---- Details ----

    [Fact]
    public void The_details_show_the_shipment_and_its_scan_history_oldest_first()
    {
        Api.Setup(api => api.GetShipmentAsync("APX-24000001", It.IsAny<CancellationToken>())).ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.InTransit));
        Api.Setup(api => api.GetScanHistoryAsync("APX-24000001", It.IsAny<CancellationToken>()))
            .ReturnsAsync([ApiAnswers.Scan(TrackingScanType.Pickup, "Portside depot", 90), ApiAnswers.Scan(TrackingScanType.InTransit, "Central hub", 30)]);

        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24000001"));

        page.WaitForAssertion(() => Assert.Equal("Ama Mensah", page.Find("#recipient-name").TextContent));
        var rows = page.FindAll("#scan-history tbody tr");
        Assert.Equal(2, rows.Count);
        Assert.Contains("Portside depot", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("CR-1042", rows[1].TextContent, StringComparison.Ordinal);
        // In transit: still editable, no longer deletable, and the page says why.
        Assert.Equal("/shipments/APX-24000001/edit", page.Find("a#edit").GetAttribute("href"));
        Assert.True(page.Find("#delete").HasAttribute("disabled"));
        Assert.Contains("Only a shipment still in Created status can be deleted", page.Find("#action-help").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TrackingStatus.Delivered)]
    [InlineData(TrackingStatus.Failed)]
    public void A_final_shipment_offers_neither_edit_nor_delete(TrackingStatus status)
    {
        ShipmentWithoutScans(status);

        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24000001"));

        page.WaitForAssertion(() => Assert.True(page.Find("button#edit").HasAttribute("disabled")));
        Assert.True(page.Find("#delete").HasAttribute("disabled"));
        Assert.Contains("which is final", page.Find("#action-help").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_tracking_number_shows_not_found()
    {
        Api.Setup(api => api.GetShipmentAsync("APX-24009999", It.IsAny<CancellationToken>())).ThrowsAsync(ApiAnswers.Problem(404, "No shipment has the tracking number APX-24009999."));

        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24009999"));

        page.WaitForAssertion(() => Assert.Equal("Shipment not found", page.Find("h1").TextContent));
        Assert.Equal("404", page.Find("[role=alert]").GetAttribute("data-status"));
    }

    [Fact]
    public void Delete_asks_first_and_cancel_deletes_nothing()
    {
        ShipmentWithoutScans(TrackingStatus.Created);
        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24000001"));
        page.WaitForAssertion(() => Assert.False(page.Find("#delete").HasAttribute("disabled")));

        page.Find("#delete").Click();
        Assert.Contains("This cannot be undone.", page.Find("[role=dialog]").TextContent, StringComparison.Ordinal);
        page.Find("#confirm-cancel").Click();

        Assert.Empty(page.FindAll("[role=dialog]"));
        Api.Verify(api => api.DeleteShipmentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void A_confirmed_delete_goes_back_to_the_list_saying_so()
    {
        ShipmentWithoutScans(TrackingStatus.Created);
        Api.Setup(api => api.DeleteShipmentAsync("APX-24000001", It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24000001"));
        page.WaitForAssertion(() => Assert.False(page.Find("#delete").HasAttribute("disabled")));

        page.Find("#delete").Click();
        page.Find("#confirm-ok").Click();

        page.WaitForAssertion(() => Assert.Equal(("/shipments?deleted=APX-24000001", false), LastVisit()));
    }

    [Fact]
    public void A_delete_refused_with_409_says_why_and_shows_the_shipment_as_it_is_now()
    {
        Api.SetupSequence(api => api.GetShipmentAsync("APX-24000001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.Created))
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.PickedUp));
        Api.Setup(api => api.GetScanHistoryAsync("APX-24000001", It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Api.Setup(api => api.DeleteShipmentAsync("APX-24000001", It.IsAny<CancellationToken>())).ThrowsAsync(ApiAnswers.Problem(409, "The shipment is no longer in Created status."));
        var page = Render<ShipmentDetails>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24000001"));
        page.WaitForAssertion(() => Assert.False(page.Find("#delete").HasAttribute("disabled")));

        page.Find("#delete").Click();
        page.Find("#confirm-ok").Click();

        page.WaitForAssertion(() => Assert.Contains("The shipment is no longer in Created status.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Contains(ApiError.Conflict, page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal("PickedUp", page.Find(".badge").GetAttribute("data-status"));
        Assert.Empty(page.FindAll("[role=dialog]"));
        Assert.Empty(Navigation.History);
    }

    // ---- Create ----

    [Fact]
    public void A_new_shipment_is_sent_trimmed_and_opens_with_created()
    {
        CreateShipmentRequest? sent = null;
        Api.Setup(api => api.CreateShipmentAsync(It.IsAny<CreateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .Callback<CreateShipmentRequest, CancellationToken>((request, _) => sent = request)
            .ReturnsAsync(ApiAnswers.Shipment("APX-24000009"));
        var page = Render<ShipmentCreate>();

        FillIn(page, trackingNumber: "apx-24000009 ");
        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Equal(("/shipments/APX-24000009?created=true", false), LastVisit()));
        Assert.Equal(("APX-24000009", "Ama Mensah", "Portside", 2.5m), (sent!.TrackingNumber, sent.RecipientName, sent.City, sent.WeightKg));
    }

    [Fact]
    public void An_incomplete_form_is_not_sent()
    {
        var page = Render<ShipmentCreate>();

        page.Find("form#shipment-form").Submit();

        Assert.Contains("Enter the tracking number.", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Enter the weight in kilograms.", page.Markup, StringComparison.Ordinal);
        Api.VerifyNoOtherCalls();
    }

    [Fact]
    public void The_apis_validation_errors_appear_next_to_their_fields()
    {
        Api.Setup(api => api.CreateShipmentAsync(It.IsAny<CreateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Invalid(("recipientPhone", "recipientPhone must have 7 to 15 digits and may contain only a leading +, spaces, hyphens and brackets."), ("$", "The request body could not be read.")));
        var page = Render<ShipmentCreate>();

        FillIn(page, phone: "12");
        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Contains(ApiError.Invalid, page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        var phoneMessage = page.Find("#recipient-phone").ParentElement!.QuerySelector(".validation-message")!;
        // The API names the field by its JSON name; next to the input it is the input's label.
        Assert.Equal("Phone must have 7 to 15 digits and may contain only a leading +, spaces, hyphens and brackets.", phoneMessage.TextContent);
        // An error for a field the form has no input for is listed in the alert instead.
        Assert.Contains("The request body could not be read.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("7 to 15 digits", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        page.Find("#recipient-phone").Change("+44 20 7946 0000");

        Assert.Empty(page.Find("#recipient-phone").ParentElement!.QuerySelectorAll(".validation-message"));
    }

    [Fact]
    public void A_tracking_number_in_use_is_reported_as_a_conflict()
    {
        Api.Setup(api => api.CreateShipmentAsync(It.IsAny<CreateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Problem(409, "A shipment with tracking number APX-24000009 already exists."));
        var page = Render<ShipmentCreate>();

        FillIn(page);
        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("already exists", page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Empty(Navigation.History);
        Assert.Equal("APX-24000009", page.Find("#new-tracking-number").GetAttribute("value"));
    }

    // ---- Edit ----

    [Fact]
    public void The_edit_form_starts_with_the_details_and_saves_them()
    {
        Api.Setup(api => api.GetShipmentAsync("APX-24000001", It.IsAny<CancellationToken>())).ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.InTransit));
        UpdateShipmentRequest? sent = null;
        Api.Setup(api => api.UpdateShipmentAsync("APX-24000001", It.IsAny<UpdateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .Callback<string, UpdateShipmentRequest, CancellationToken>((_, request, _) => sent = request)
            .ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.InTransit, city: "Hillcrest"));
        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24000001"));
        page.WaitForAssertion(() => Assert.Equal("Ama Mensah", page.Find("#recipient-name").GetAttribute("value")));

        page.Find("#city").Change("Hillcrest");
        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Equal(("/shipments/APX-24000001?saved=true", false), LastVisit()));
        Assert.Equal(("Ama Mensah", "Hillcrest", 2.5m), (sent!.RecipientName, sent.City, sent.WeightKg));
    }

    [Theory]
    [InlineData(403, ApiError.Forbidden)]
    [InlineData(409, ApiError.Conflict)]
    public void A_refused_save_keeps_the_form_and_says_why(int status, string title)
    {
        Api.Setup(api => api.GetShipmentAsync("APX-24000001", It.IsAny<CancellationToken>())).ReturnsAsync(ApiAnswers.Shipment(status: TrackingStatus.OutForDelivery));
        Api.Setup(api => api.UpdateShipmentAsync("APX-24000001", It.IsAny<UpdateShipmentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ApiAnswers.Problem(status, "The shipment is Delivered and can no longer be edited."));
        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24000001"));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form#shipment-form")));

        page.Find("form#shipment-form").Submit();

        page.WaitForAssertion(() => Assert.Contains(title, page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Equal(status.ToString(System.Globalization.CultureInfo.InvariantCulture), page.Find("[role=alert]").GetAttribute("data-status"));
        Assert.NotEmpty(page.FindAll("form#shipment-form"));
        Assert.Empty(Navigation.History);
    }

    [Fact]
    public void Editing_a_shipment_that_does_not_exist_shows_not_found_and_no_form()
    {
        Api.Setup(api => api.GetShipmentAsync("APX-24009999", It.IsAny<CancellationToken>())).ThrowsAsync(ApiAnswers.Problem(404, "No shipment has the tracking number APX-24009999."));

        var page = Render<ShipmentEdit>(parameters => parameters.Add(p => p.TrackingNumber, "APX-24009999"));

        page.WaitForAssertion(() => Assert.Contains(ApiError.NotFound, page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("form#shipment-form"));
    }

    private Moq.Language.Flow.ISetup<IApexPostClient, Task<PagedResponseOfShipmentResponse>> List(int page, int pageSize, TrackingStatus? status, string? city) =>
        Api.Setup(api => api.ListShipmentsAsync(page, pageSize, status, city, It.IsAny<CancellationToken>()));

    private void ShipmentWithoutScans(TrackingStatus status)
    {
        Api.Setup(api => api.GetShipmentAsync("APX-24000001", It.IsAny<CancellationToken>())).ReturnsAsync(ApiAnswers.Shipment(status: status));
        Api.Setup(api => api.GetScanHistoryAsync("APX-24000001", It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    private static void FillIn(IRenderedComponent<ShipmentCreate> page, string trackingNumber = "APX-24000009", string phone = "+44 20 7946 0000")
    {
        page.Find("#new-tracking-number").Change(trackingNumber);
        page.Find("#recipient-name").Change("Ama Mensah");
        page.Find("#recipient-phone").Change(phone);
        page.Find("#recipient-address").Change("12 Harbour Road");
        page.Find("#city").Change("Portside");
        page.Find("#weight").Change("2.5");
    }
}

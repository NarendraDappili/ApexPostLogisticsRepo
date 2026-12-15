using System.ComponentModel.DataAnnotations;
using ApexPost.Admin.Shipments;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;

namespace ApexPost.Admin.Tests.Shipments;

/// <summary>The forms catch the obvious mistakes in plain words, and send the API trimmed values.</summary>
public sealed class ShipmentFormsTests
{
    [Fact]
    public void A_complete_form_becomes_a_trimmed_create_request()
    {
        var form = new NewShipmentForm { TrackingNumber = " apx-24000009 ", RecipientName = " Ama Mensah ", RecipientPhone = " +44 20 7946 0000", RecipientAddress = "12 Harbour Road ", City = " Portside", WeightKg = 2.5m };

        Assert.Empty(Errors(form));
        var request = form.ToCreateRequest();
        Assert.Equal(("APX-24000009", "Ama Mensah", "+44 20 7946 0000", "12 Harbour Road", "Portside", 2.5m),
            (request.TrackingNumber, request.RecipientName, request.RecipientPhone, request.RecipientAddress, request.City, request.WeightKg));
    }

    [Fact]
    public void An_empty_form_names_every_missing_field()
    {
        var messages = Errors(new NewShipmentForm());

        Assert.Equal(
            ["Enter a phone number the courier can call.", "Enter the delivery address.", "Enter the delivery city.", "Enter the recipient's name.", "Enter the tracking number.", "Enter the weight in kilograms."],
            messages.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("APX-2400001")]
    [InlineData("APX-240000011")]
    [InlineData("ABC-24000001")]
    [InlineData("APX-2400000١")]
    public void A_tracking_number_in_another_form_is_refused(string trackingNumber)
    {
        var form = Valid();
        form.TrackingNumber = trackingNumber;

        Assert.Contains("A tracking number is APX- followed by eight digits, for example APX-24000001.", Errors(form));
        Assert.Null(TrackingNumbers.Normalise(trackingNumber));
    }

    // SF-26 (SonarQube S6444): the box and the form match text the admin typed or pasted, so neither may run unbounded.
    [Fact]
    public void Matching_a_tracking_number_is_bounded_in_time()
    {
        var attribute = typeof(NewShipmentForm).GetProperty(nameof(NewShipmentForm.TrackingNumber))!
            .GetCustomAttributes(typeof(RegularExpressionAttribute), inherit: false).Cast<RegularExpressionAttribute>().Single();

        Assert.Equal(TimeSpan.FromMilliseconds(100), TrackingNumbers.Matcher().MatchTimeout);
        Assert.Equal(100, attribute.MatchTimeoutInMilliseconds);
    }

    [Fact]
    public void A_very_long_pasted_text_is_refused_as_a_tracking_number()
    {
        var pasted = "APX-" + new string(' ', 100_000) + "24000001";
        var form = Valid();
        form.TrackingNumber = pasted;

        Assert.Null(TrackingNumbers.Normalise(pasted));
        Assert.Contains("A tracking number is APX- followed by eight digits, for example APX-24000001.", Errors(form));
    }

    [Theory]
    [InlineData("0.05")]
    [InlineData("70.5")]
    public void A_weight_outside_the_apis_range_is_refused(string weight)
    {
        var form = Valid();
        form.WeightKg = decimal.Parse(weight, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Contains("The weight must be from 0.1 to 70 kg.", Errors(form));
    }

    [Fact]
    public void The_edit_form_starts_from_the_shipment_and_sends_every_detail()
    {
        var form = ShipmentDetailsForm.From(ApiAnswers.Shipment());
        form.City = " Hillcrest ";

        var request = form.ToUpdateRequest();

        Assert.Equal(("Ama Mensah", "+44 20 7946 0000", "12 Harbour Road", "Hillcrest", 2.5m),
            (request.RecipientName, request.RecipientPhone, request.RecipientAddress, request.City, request.WeightKg));
    }

    [Theory]
    [InlineData(TrackingStatus.Created, true, true)]
    [InlineData(TrackingStatus.PickedUp, true, false)]
    [InlineData(TrackingStatus.OutForDelivery, true, false)]
    [InlineData(TrackingStatus.Delivered, false, false)]
    [InlineData(TrackingStatus.Failed, false, false)]
    public void Edit_and_delete_are_offered_only_where_the_api_allows_them(TrackingStatus status, bool canEdit, bool canDelete) =>
        Assert.Equal((canEdit, canDelete), (ShipmentStatuses.CanEdit(status), ShipmentStatuses.CanDelete(status)));

    private static NewShipmentForm Valid() => new() { TrackingNumber = "APX-24000009", RecipientName = "Ama Mensah", RecipientPhone = "+44 20 7946 0000", RecipientAddress = "12 Harbour Road", City = "Portside", WeightKg = 2.5m };

    private static List<string> Errors(object form)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true);
        return [.. results.Select(result => result.ErrorMessage!)];
    }
}

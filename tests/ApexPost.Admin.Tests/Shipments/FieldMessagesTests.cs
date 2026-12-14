using ApexPost.Admin.Api;
using ApexPost.Admin.Shipments;

namespace ApexPost.Admin.Tests.Shipments;

/// <summary>The API's validation messages name a field by its JSON name; next to an input they use its label.</summary>
public sealed class FieldMessagesTests
{
    [Theory]
    [InlineData("recipientPhone must have 7 to 15 digits.", "recipientPhone", "Phone", "Phone must have 7 to 15 digits.")]
    [InlineData("The recipientName field is required.", "recipientName", "Recipient name", "The Recipient name field is required.")]
    [InlineData("RecipientPhone must have 7 to 15 digits.", "recipientPhone", "Phone", "Phone must have 7 to 15 digits.")]
    [InlineData("recipientPhoneNumber is not a field of this form.", "recipientPhone", "Phone", "RecipientPhoneNumber is not a field of this form.")]
    [InlineData("must not be empty.", "city", "City", "Must not be empty.")]
    [InlineData("weightKg must be from 0.1 to 70.", "weightKg", "Weight $1", "Weight $1 must be from 0.1 to 70.")]
    [InlineData("", "city", "City", "")]
    public void A_json_field_name_becomes_the_label(string message, string jsonName, string label, string expected) =>
        Assert.Equal(expected, FieldMessages.Readable(message, jsonName, label));

    [Theory]
    [InlineData(nameof(ShipmentDetailsForm.RecipientName), "Recipient name")]
    [InlineData(nameof(ShipmentDetailsForm.RecipientPhone), "Phone")]
    [InlineData(nameof(ShipmentDetailsForm.WeightKg), "Weight")]
    [InlineData(nameof(NewShipmentForm.TrackingNumber), "Tracking number")]
    public void The_label_is_the_display_name_of_the_form_property(string property, string label) =>
        Assert.Equal(label, FieldMessages.LabelOf(typeof(NewShipmentForm).GetProperty(property)!));

    [Fact]
    public void A_property_without_a_display_name_is_labelled_by_its_name() =>
        Assert.Equal(nameof(string.Length), FieldMessages.LabelOf(typeof(string).GetProperty(nameof(string.Length))!));
}

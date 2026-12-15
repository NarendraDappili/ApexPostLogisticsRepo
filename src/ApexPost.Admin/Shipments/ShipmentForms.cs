using System.ComponentModel.DataAnnotations;
using ApexPost.Client;

namespace ApexPost.Admin.Shipments;

/// <summary>
/// The editable details of a shipment, as the form holds them. The checks here only catch the obvious mistakes before
/// a round trip, with messages in plain words; the API checks everything again, including the phone number's format,
/// and its answers are shown next to the same fields (ServerValidation). The display names are the labels of the
/// inputs: ServerValidation uses them in place of the API's JSON field names.
/// </summary>
public class ShipmentDetailsForm
{
    [Display(Name = "Recipient name")]
    [Required(ErrorMessage = "Enter the recipient's name.")]
    [StringLength(100, ErrorMessage = "The name has at most 100 characters.")]
    public string? RecipientName { get; set; }

    [Display(Name = "Phone")]
    [Required(ErrorMessage = "Enter a phone number the courier can call.")]
    [StringLength(30, ErrorMessage = "The phone number is too long.")]
    public string? RecipientPhone { get; set; }

    [Display(Name = "Address")]
    [Required(ErrorMessage = "Enter the delivery address.")]
    [StringLength(200, ErrorMessage = "The address has at most 200 characters.")]
    public string? RecipientAddress { get; set; }

    [Display(Name = "City")]
    [Required(ErrorMessage = "Enter the delivery city.")]
    [StringLength(80, ErrorMessage = "The city has at most 80 characters.")]
    public string? City { get; set; }

    [Display(Name = "Weight")]
    [Required(ErrorMessage = "Enter the weight in kilograms.")]
    [Range(typeof(decimal), "0.1", "70", ErrorMessage = "The weight must be from 0.1 to 70 kg.")]
    public decimal? WeightKg { get; set; }

    public static ShipmentDetailsForm From(ShipmentResponse shipment)
    {
        ArgumentNullException.ThrowIfNull(shipment);
        return new ShipmentDetailsForm
        {
            RecipientName = shipment.Recipient.Name,
            RecipientPhone = shipment.Recipient.Phone,
            RecipientAddress = shipment.Recipient.Address,
            City = shipment.Recipient.City,
            WeightKg = shipment.WeightKg,
        };
    }

    public UpdateShipmentRequest ToUpdateRequest() => new()
    {
        RecipientName = RecipientName?.Trim() ?? string.Empty,
        RecipientPhone = RecipientPhone?.Trim() ?? string.Empty,
        RecipientAddress = RecipientAddress?.Trim() ?? string.Empty,
        City = City?.Trim() ?? string.Empty,
        WeightKg = WeightKg ?? 0,
    };
}

/// <summary>A new shipment: its details and the tracking number, which the back office chooses.</summary>
public sealed class NewShipmentForm : ShipmentDetailsForm
{
    [Display(Name = "Tracking number")]
    [Required(ErrorMessage = "Enter the tracking number.")]
    [RegularExpression(TrackingNumbers.Pattern, ErrorMessage = "A tracking number is APX- followed by eight digits, for example APX-24000001.",
        MatchTimeoutInMilliseconds = TrackingNumbers.MatchTimeoutMilliseconds)]
    public string? TrackingNumber { get; set; }

    public CreateShipmentRequest ToCreateRequest() => new()
    {
        TrackingNumber = TrackingNumber?.Trim().ToUpperInvariant() ?? string.Empty,
        RecipientName = RecipientName?.Trim() ?? string.Empty,
        RecipientPhone = RecipientPhone?.Trim() ?? string.Empty,
        RecipientAddress = RecipientAddress?.Trim() ?? string.Empty,
        City = City?.Trim() ?? string.Empty,
        WeightKg = WeightKg ?? 0,
    };
}

/// <summary>The tracking-number rule shared by the forms and the "open by tracking number" box.</summary>
public static partial class TrackingNumbers
{
    /// <summary>The API's own pattern: APX- and eight ASCII digits. Surrounding spaces and lower case are forgiven.</summary>
    public const string Pattern = @"^\s*[Aa][Pp][Xx]-[0-9]{8}\s*$";

    /// <summary>
    /// How long one match may run. The box takes any text the admin types or pastes, so the regex is bounded
    /// (SonarQube S6444, SF-26): a match that runs longer throws instead of holding the circuit's thread.
    /// </summary>
    internal const int MatchTimeoutMilliseconds = 100;

    /// <summary>The tracking number in the API's form, or null if it is not one.</summary>
    public static string? Normalise(string? value) =>
        value is not null && Matcher().IsMatch(value) ? value.Trim().ToUpperInvariant() : null;

    /// <summary>The pattern, compiled when the panel is built, with its timeout.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(Pattern, System.Text.RegularExpressions.RegexOptions.None, MatchTimeoutMilliseconds)]
    internal static partial System.Text.RegularExpressions.Regex Matcher();
}

/// <summary>What the panel says about each status, and what an admin may still do in it.</summary>
public static class ShipmentStatuses
{
    public static IReadOnlyList<TrackingStatus> All { get; } = Enum.GetValues<TrackingStatus>();

    public static string Label(TrackingStatus status) => status switch
    {
        TrackingStatus.Created => "Created",
        TrackingStatus.PickedUp => "Picked up",
        TrackingStatus.InTransit => "In transit",
        TrackingStatus.OutForDelivery => "Out for delivery",
        TrackingStatus.Delivered => "Delivered",
        TrackingStatus.Failed => "Delivery failed",
        _ => status.ToString(),
    };

    /// <summary>The Bootstrap colour of the status badge.</summary>
    public static string BadgeClass(TrackingStatus status) => status switch
    {
        TrackingStatus.Created => "text-bg-secondary",
        TrackingStatus.PickedUp or TrackingStatus.InTransit => "text-bg-info",
        TrackingStatus.OutForDelivery => "text-bg-primary",
        TrackingStatus.Delivered => "text-bg-success",
        TrackingStatus.Failed => "text-bg-danger",
        _ => "text-bg-light",
    };

    /// <summary>The API refuses to edit a Delivered or Failed shipment (409).</summary>
    public static bool CanEdit(TrackingStatus status) => status is not (TrackingStatus.Delivered or TrackingStatus.Failed);

    /// <summary>The API deletes only a shipment still in Created status (409 otherwise).</summary>
    public static bool CanDelete(TrackingStatus status) => status == TrackingStatus.Created;

    public static string ScanLabel(TrackingScanType scanType) => scanType switch
    {
        TrackingScanType.Pickup => "Picked up",
        TrackingScanType.InTransit => "In transit",
        TrackingScanType.Delivered => "Delivered",
        TrackingScanType.Failed => "Delivery failed",
        _ => scanType.ToString(),
    };
}

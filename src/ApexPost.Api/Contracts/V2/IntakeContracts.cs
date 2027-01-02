using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ApexPost.Api.Validation;
using ApexPost.Application.Tracking;
using ApexPost.Domain.Entities;
using ApexPost.Domain.Enums;

namespace ApexPost.Api.Contracts.V2;

// The XML comments are written for API clients (see ShipmentRequests.cs).

/// <summary>A parcel received at a branch counter. Its photo stays on the device and is not sent.</summary>
public sealed class RecordIntakeRequest : IValidatableObject
{
    /// <summary>The shipment's tracking number: APX- followed by eight digits. The shipment must exist.</summary>
    /// <example>APX-24000001</example>
    [Required]
    [RegularExpression(CreateShipmentRequest.TrackingNumberPattern, ErrorMessage = "{0} must be APX- followed by eight digits, for example APX-24000001.")]
    public string? TrackingNumber { get; init; }

    /// <summary>The state of the parcel: Good, Damaged, Wet or Opened. Its number (0 to 3) is accepted too.</summary>
    /// <example>Damaged</example>
    [Required]
    [EnumDataType(typeof(ParcelCondition), ErrorMessage = "{0} is not a known parcel condition.")]
    [JsonConverter(typeof(JsonStringEnumConverter<ParcelCondition>))]
    public ParcelCondition? Condition { get; init; }

    /// <summary>Optional notes from the counter, up to 300 characters.</summary>
    /// <example>One corner is dented.</example>
    [StringLength(Intake.NotesMaxLength)]
    public string? Notes { get; init; }

    /// <summary>Where the parcel was received, in degrees from -90 to 90. Send it with the longitude, or leave both out.</summary>
    /// <example>51.5074</example>
    [Range(-Intake.MaximumLatitude, Intake.MaximumLatitude)]
    public double? Latitude { get; init; }

    /// <summary>Where the parcel was received, in degrees from -180 to 180. Send it with the latitude, or leave both out.</summary>
    /// <example>-0.1278</example>
    [Range(-Intake.MaximumLongitude, Intake.MaximumLongitude)]
    public double? Longitude { get; init; }

    /// <summary>How far off the position may be, in metres. Only with a latitude and a longitude.</summary>
    /// <example>12.5</example>
    [Range(0, double.MaxValue, ErrorMessage = "{0} must be 0 or more.")]
    public double? AccuracyMeters { get; init; }

    /// <summary>When the counter received the parcel, by the device clock. At most 5 minutes ahead of the server clock; it can be long ago, because an intake made offline is sent later.</summary>
    /// <example>2026-11-02T08:30:00Z</example>
    [Required]
    [NotInFuture]
    public DateTimeOffset? CapturedAtUtc { get; init; }

    /// <summary>Custom rule: half a position is no position.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // MVC keys an object-level result by the member name exactly as given, so give the JSON name.
        if (Latitude is null && Longitude is not null) yield return new ValidationResult("latitude is required with a longitude.", ["latitude"]);
        if (Longitude is null && Latitude is not null) yield return new ValidationResult("longitude is required with a latitude.", ["longitude"]);
        if (AccuracyMeters is not null && Latitude is null && Longitude is null) yield return new ValidationResult("accuracyMeters needs a latitude and a longitude.", ["accuracyMeters"]);
    }

    internal NewIntake ToApplication() => new(TrackingNumber!, Condition!.Value, Notes, Latitude, Longitude, AccuracyMeters, CapturedAtUtc!.Value);
}

/// <summary>An intake as the server stored it.</summary>
/// <param name="Id">The ID the server gave the intake.</param>
/// <param name="TrackingNumber">APX- followed by eight digits.</param>
/// <param name="Condition">The state of the parcel: Good, Damaged, Wet or Opened.</param>
/// <param name="Notes">The counter's notes, if any.</param>
/// <param name="Latitude">Where the parcel was received; null when the device had no position.</param>
/// <param name="Longitude">Where the parcel was received; null when the device had no position.</param>
/// <param name="AccuracyMeters">How far off the position may be, in metres, if known.</param>
/// <param name="CapturedAtUtc">When the counter received the parcel, by the device clock.</param>
/// <param name="ReceivedAtUtc">When the server stored the intake.</param>
public sealed record IntakeResponse(
    Guid Id,
    string TrackingNumber,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ParcelCondition>))] ParcelCondition Condition,
    string? Notes,
    double? Latitude,
    double? Longitude,
    double? AccuracyMeters,
    DateTimeOffset CapturedAtUtc,
    DateTimeOffset ReceivedAtUtc)
{
    internal static IntakeResponse From(IntakeView view) => new(
        view.Id, view.TrackingNumber, view.Condition, view.Notes, view.Latitude, view.Longitude, view.AccuracyMeters, view.CapturedAtUtc, view.ReceivedAtUtc);
}

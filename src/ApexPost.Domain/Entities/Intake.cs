using ApexPost.Domain.Enums;
using ApexPost.Domain.ValueObjects;

namespace ApexPost.Domain.Entities;

/// <summary>
/// A parcel received at a branch counter: its condition, and when and where that was. It is a record of what happened,
/// so it never changes, and it does not move the shipment's status. The photo stays on the device that took it.
/// </summary>
public sealed class Intake
{
    /// <summary>The length the Branch app allows.</summary>
    public const int NotesMaxLength = 300;
    public const double MaximumLatitude = 90;
    public const double MaximumLongitude = 180;

    public Intake(
        Guid id,
        TrackingNumber trackingNumber,
        ParcelCondition condition,
        string? notes,
        double? latitude,
        double? longitude,
        double? accuracyMeters,
        DateTimeOffset capturedAtUtc,
        DateTimeOffset receivedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(trackingNumber);
        if (id == Guid.Empty) throw new ArgumentException("An intake needs an ID.", nameof(id));
        if (!Enum.IsDefined(condition)) throw new ArgumentOutOfRangeException(nameof(condition), "The condition is not a known parcel condition.");
        if (latitude is null != longitude is null) throw new ArgumentException("Latitude and longitude belong together: send both or neither.", latitude is null ? nameof(latitude) : nameof(longitude));
        if (latitude is not null and not (>= -MaximumLatitude and <= MaximumLatitude)) throw new ArgumentOutOfRangeException(nameof(latitude), "The latitude must be between -90 and 90.");
        if (longitude is not null and not (>= -MaximumLongitude and <= MaximumLongitude)) throw new ArgumentOutOfRangeException(nameof(longitude), "The longitude must be between -180 and 180.");
        if (accuracyMeters is not null && latitude is null) throw new ArgumentException("An accuracy needs a latitude and a longitude.", nameof(accuracyMeters));
        if (accuracyMeters is not null and not (>= 0 and < double.PositiveInfinity)) throw new ArgumentOutOfRangeException(nameof(accuracyMeters), "The accuracy must be 0 or more metres.");

        Id = id;
        TrackingNumber = trackingNumber;
        Condition = condition;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (Notes?.Length > NotesMaxLength) throw new ArgumentException($"Must be at most {NotesMaxLength} characters.", nameof(notes));
        Latitude = latitude;
        Longitude = longitude;
        AccuracyMeters = accuracyMeters;
        CapturedAtUtc = capturedAtUtc.ToUniversalTime();
        ReceivedAtUtc = receivedAtUtc.ToUniversalTime();
    }

    public Guid Id { get; }

    public TrackingNumber TrackingNumber { get; }

    public ParcelCondition Condition { get; }

    public string? Notes { get; }

    /// <summary>Null, with the longitude, when the device could not find its position.</summary>
    public double? Latitude { get; }

    public double? Longitude { get; }

    /// <summary>How far off the position may be.</summary>
    public double? AccuracyMeters { get; }

    /// <summary>When the counter received the parcel, by the device clock. It can be long before the server hears of it.</summary>
    public DateTimeOffset CapturedAtUtc { get; }

    /// <summary>When the server stored the intake, by the server clock.</summary>
    public DateTimeOffset ReceivedAtUtc { get; }
}

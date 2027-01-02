using ApexPost.Domain.Entities;
using ApexPost.Domain.Enums;

namespace ApexPost.Application.Tracking;

/// <summary>A parcel received at a counter, as the API received it; the domain checks every value.</summary>
public sealed record NewIntake(
    string TrackingNumber,
    ParcelCondition Condition,
    string? Notes,
    double? Latitude,
    double? Longitude,
    double? AccuracyMeters,
    DateTimeOffset CapturedAtUtc);

public sealed record IntakeView(
    Guid Id,
    string TrackingNumber,
    ParcelCondition Condition,
    string? Notes,
    double? Latitude,
    double? Longitude,
    double? AccuracyMeters,
    DateTimeOffset CapturedAtUtc,
    DateTimeOffset ReceivedAtUtc)
{
    public static IntakeView From(Intake intake) => new(
        intake.Id, intake.TrackingNumber.Value, intake.Condition, intake.Notes,
        intake.Latitude, intake.Longitude, intake.AccuracyMeters, intake.CapturedAtUtc, intake.ReceivedAtUtc);
}

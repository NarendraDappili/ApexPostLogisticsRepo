namespace ApexPost.Branch.Models;

/// <summary>The state of a parcel when the counter received it.</summary>
public enum ParcelCondition
{
    Good,
    Damaged,
    Wet,
    Opened,
}

/// <summary>A place on the map, how far off it may be, and when the device measured it.</summary>
public sealed record GeoPosition(double Latitude, double Longitude, double? AccuracyMeters, DateTimeOffset ReadAtUtc);

/// <summary>
/// A parcel received at the counter. The API has no place for it, so it stays on this device. <see cref="PhotoFile"/>
/// is only the name of the file: the folder of the app's data can change when the app is updated.
/// </summary>
public sealed record Intake(
    string TrackingNumber,
    DateTimeOffset ReceivedAtUtc,
    ParcelCondition Condition,
    string? Notes,
    string? PhotoFile,
    GeoPosition? Position);

/// <summary>A photo in the app's folder, with its size as the camera made it and as it is kept.</summary>
public sealed record StoredPhoto(string File, long OriginalBytes, long Bytes);

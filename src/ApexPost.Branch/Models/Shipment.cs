namespace ApexPost.Branch.Models;

/// <summary>A shipment as the API returns it. It is never changed in the app: after a save, the app reads it again.</summary>
public sealed record Shipment(
    string TrackingNumber,
    ShipmentStatus Status,
    decimal WeightKg,
    string RecipientName,
    string RecipientPhone,
    string RecipientAddress,
    string City,
    LatestScan? LatestScan);

/// <summary>The most recent scan, which the API returns together with the shipment.</summary>
public sealed record LatestScan(ScanType Type, string Location, DateTimeOffset ScannedAtUtc);

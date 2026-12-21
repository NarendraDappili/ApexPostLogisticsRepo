namespace ApexPost.Branch.Models;

/// <summary>What a courier's scan recorded. The names are the API's own (TrackingScanType).</summary>
public enum ScanType
{
    Pickup,
    InTransit,
    Delivered,
    Failed,
}

/// <summary>One entry of a shipment's scan history.</summary>
public sealed record Scan(string ScanId, ScanType Type, string Location, string CourierId, DateTimeOffset ScannedAtUtc, string? Notes);

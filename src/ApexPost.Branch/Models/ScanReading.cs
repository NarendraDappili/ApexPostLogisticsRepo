namespace ApexPost.Branch.Models;

/// <summary>A code the camera read, and how long that took from the first picture on.</summary>
public sealed record ScanReading(string Text, TimeSpan Time);

/// <summary>How the scanner's frame looks after a scan.</summary>
public enum ScanOutcome
{
    None,
    Accepted,
    Rejected,
}

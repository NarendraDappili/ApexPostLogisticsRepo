namespace ApexPost.Branch.Models;

/// <summary>A code the camera read, and how long that took from the first picture on.</summary>
public sealed record ScanReading(string Text, TimeSpan Time)
{
    /// <summary>The code of the last reading, which has not left the picture since: the same label and not another scan.</summary>
    public bool IsStillInView { get; init; }
}

/// <summary>How the scanner's frame looks after a scan.</summary>
public enum ScanOutcome
{
    None,
    Accepted,
    Rejected,
}

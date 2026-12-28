namespace ApexPost.Branch.Models;

/// <summary>Why the scanner is open. One scanner page serves all three.</summary>
public enum ScanPurpose
{
    /// <summary>Opens the scanned shipment, or offers to create it.</summary>
    Find,

    /// <summary>Returns the scanned number to the counter intake.</summary>
    Intake,

    /// <summary>Returns the scanned number to the dispatch bag.</summary>
    Bag,
}

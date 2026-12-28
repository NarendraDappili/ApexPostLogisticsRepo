namespace ApexPost.Branch.Models;

/// <summary>An ApexPost branch, as it stands in Resources/Raw/branches.json.</summary>
public sealed record BranchOffice(string Name, string City, string Address, string Phone, string Hours, double Latitude, double Longitude)
{
    /// <summary>For the converter that shows coordinates.</summary>
    public GeoPosition Position => new(Latitude, Longitude, AccuracyMeters: null, default);
}

/// <summary>A branch in the finder's list, with its distance once the app knows where the device is.</summary>
public sealed record BranchDistance(BranchOffice Branch, double? Meters);

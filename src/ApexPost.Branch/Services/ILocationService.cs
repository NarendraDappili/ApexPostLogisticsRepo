using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>Why there is no position, although the app may ask for one.</summary>
public enum LocationProblem
{
    None,

    /// <summary>Location is off for the whole device.</summary>
    TurnedOff,

    /// <summary>Nothing was found in time, for example deep inside a building.</summary>
    TimedOut,

    NotAvailable,
}

/// <summary>A position with the time it took, or the reason why there is none.</summary>
public sealed record LocationReading(GeoPosition? Position, TimeSpan Time, LocationProblem Problem = LocationProblem.None);

/// <summary>Where the device is now. The permission is asked for separately, through <see cref="IDeviceAccess"/>.</summary>
public interface ILocationService
{
    /// <summary>Medium or High: chosen in Settings and kept on the device.</summary>
    GeolocationAccuracy Accuracy { get; set; }

    Task<LocationReading> ReadAsync();
}

using System.Diagnostics;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed class LocationService : ILocationService
{
    private const string PreferenceKey = "gpsAccuracy";

    // Decision D3. The last known position is never used: it can be hours old, and this one proves where a parcel is.
    private const GeolocationAccuracy DefaultAccuracy = GeolocationAccuracy.High;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public GeolocationAccuracy Accuracy
    {
        get => Enum.TryParse<GeolocationAccuracy>(Preferences.Default.Get(PreferenceKey, string.Empty), out var accuracy) ? accuracy : DefaultAccuracy;
        set => Preferences.Default.Set(PreferenceKey, value.ToString());
    }

    public async Task<LocationReading> ReadAsync()
    {
        var time = Stopwatch.StartNew();
        // At its own timeout the request returns the best position so far, such as an approximate one. This limit is a
        // little later, and only for a device that does not keep to the first.
        using var limit = new CancellationTokenSource(Timeout + TimeSpan.FromSeconds(2));
        try
        {
            var found = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(Accuracy, Timeout), limit.Token);
            return found is null
                ? new LocationReading(null, time.Elapsed, LocationProblem.TimedOut)
                : new LocationReading(new GeoPosition(found.Latitude, found.Longitude, found.Accuracy, found.Timestamp.ToUniversalTime()), time.Elapsed);
        }
        catch (OperationCanceledException)
        {
            return new LocationReading(null, time.Elapsed, LocationProblem.TimedOut);
        }
        catch (FeatureNotEnabledException)
        {
            return new LocationReading(null, time.Elapsed, LocationProblem.TurnedOff);
        }
        catch (FeatureNotSupportedException)
        {
            return new LocationReading(null, time.Elapsed, LocationProblem.NotAvailable);
        }
    }
}

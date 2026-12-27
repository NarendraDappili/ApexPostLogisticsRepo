namespace ApexPost.Branch.Navigation;

/// <summary>The names of the parameters that travel with a route, and how a ViewModel reads them.</summary>
public static class RouteParameters
{
    /// <summary>Text: the shipment to open, or the number to fill in on the form for a new shipment.</summary>
    public const string TrackingNumber = "trackingNumber";

    /// <summary>Text: the status the list shows, by its name, or <see cref="AllStatuses"/>.</summary>
    public const string Status = "status";

    public const string AllStatuses = "all";

    /// <summary>Text: why the scanner is opened, one of <see cref="Models.ScanPurpose"/>.</summary>
    public const string Purpose = "purpose";

    /// <summary>Object: the <see cref="Models.Shipment"/> to edit.</summary>
    public const string Shipment = "shipment";

    /// <summary>Object: the closed <see cref="Models.DispatchBag"/> to summarise.</summary>
    public const string Bag = "bag";

    /// <summary>Object: what the scanner read, returned to the page that opened it. For a bag, a list of numbers.</summary>
    public const string ScannedValue = "scannedValue";

    /// <summary>The text of a parameter in the URI, or null. Shell gives it to a ViewModel still escaped.</summary>
    public static string? Text(this IDictionary<string, object> query, string name)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.TryGetValue(name, out var value) && value is string text ? Uri.UnescapeDataString(text) : null;
    }
}

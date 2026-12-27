using ApexPost.Branch.Views;

namespace ApexPost.Branch.Navigation;

/// <summary>
/// Every route of the app. AppShell.xaml gives the first four to the flyout items; <see cref="Register"/> gives each of
/// the others its page. All navigation uses these names, so a route cannot be spelled differently in two places.
/// </summary>
public static class Routes
{
    public const string Dashboard = "dashboard";
    public const string Shipments = "shipments";
    public const string NewShipment = "newshipment";
    public const string Settings = "settings";

    public const string ShipmentDetails = "shipment-details";
    public const string ShipmentEdit = "shipment-edit";
    public const string Scanner = "scanner";
    public const string Intake = "intake";
    public const string DispatchBag = "dispatch-bag";
    public const string BagSummary = "bag-summary";
    public const string Label = "label";
    public const string CsvImport = "csv-import";
    public const string BranchFinder = "branch-finder";
    public const string DayReport = "day-report";

    /// <summary>One page back.</summary>
    public const string Back = "..";

    /// <summary>Registers the pages that open on top of another one. Called once, when the app starts.</summary>
    public static void Register()
    {
        Routing.RegisterRoute(ShipmentDetails, typeof(ShipmentDetailsPage));
        Routing.RegisterRoute(ShipmentEdit, typeof(EditShipmentPage));
        Routing.RegisterRoute(Scanner, typeof(ScannerPage));
        // These open a simple page until their use case is built.
        Routing.RegisterRoute(Intake, typeof(PlaceholderPage));
        Routing.RegisterRoute(DispatchBag, typeof(PlaceholderPage));
        Routing.RegisterRoute(BagSummary, typeof(PlaceholderPage));
        Routing.RegisterRoute(Label, typeof(PlaceholderPage));
        Routing.RegisterRoute(CsvImport, typeof(PlaceholderPage));
        Routing.RegisterRoute(BranchFinder, typeof(PlaceholderPage));
        Routing.RegisterRoute(DayReport, typeof(PlaceholderPage));
    }

    /// <summary>The absolute form, such as "//shipments": it switches to that flyout item from anywhere in the app.</summary>
    public static string Absolute(string route) => $"//{route}";

    /// <summary>The form that replaces the current page, such as "../shipment-details": Back then skips this page.</summary>
    public static string Replace(string route) => $"{Back}/{route}";

    /// <summary>Adds a query parameter: "shipment-details" becomes "shipment-details?trackingNumber=APX-12345678".</summary>
    public static string With(this string route, string parameter, string value)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(value);
        return $"{route}{(route.Contains('?', StringComparison.Ordinal) ? '&' : '?')}{parameter}={Uri.EscapeDataString(value)}";
    }
}

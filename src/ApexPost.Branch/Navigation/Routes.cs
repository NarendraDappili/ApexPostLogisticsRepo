namespace ApexPost.Branch.Navigation;

/// <summary>
/// The routes of the Shell's flyout items. AppShell.xaml gives them to the items and every GoToAsync call uses them,
/// so a route cannot be spelled differently in the two places.
/// </summary>
public static class Routes
{
    public const string Dashboard = "dashboard";
    public const string Shipments = "shipments";
    public const string NewShipment = "newshipment";
    public const string Settings = "settings";

    /// <summary>The absolute form, such as "//shipments": it switches to that flyout item from anywhere in the app.</summary>
    public static string Absolute(string route) => $"//{route}";
}

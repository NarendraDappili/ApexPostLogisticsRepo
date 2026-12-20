using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The signed-in app: the flyout with its four routes. It creates each page with its ViewModel when the page is first
/// opened, and gives the ViewModels the navigation they need as plain functions.
/// </summary>
public partial class AppShell : Shell
{
    public AppShell(IShipmentDataService data, Action signedOut)
    {
        InitializeComponent();
        BindingContext = data.User;

        // Created here and not with its page, because the dashboard sets its filter before the page is first opened.
        var shipments = new ShipmentsViewModel(
            data,
            openDetails: shipment => Navigation.PushAsync(new ShipmentDetailsPage(new ShipmentDetailsViewModel(data, shipment))),
            openNewShipment: () => OpenAsync(Routes.NewShipment));

        DashboardContent.ContentTemplate = new DataTemplate(() => new DashboardPage(new DashboardViewModel(
            data,
            openShipments: status =>
            {
                shipments.ShowOnly(status);
                return OpenAsync(Routes.Shipments);
            },
            openNewShipment: () => OpenAsync(Routes.NewShipment),
            openSettings: () => OpenAsync(Routes.Settings))));
        ShipmentsContent.ContentTemplate = new DataTemplate(() => new ShipmentsPage(shipments));
        NewShipmentContent.ContentTemplate = new DataTemplate(() => new PlaceholderPage("New shipment", Routes.NewShipment));
        SettingsContent.ContentTemplate = new DataTemplate(() => new SettingsPage(new SettingsViewModel(
            data,
            ApiAddress.Value,
            isDarkTheme: Application.Current!.UserAppTheme == AppTheme.Dark,
            useDarkTheme: dark => AppThemes.Apply(Application.Current!, dark ? AppTheme.Dark : AppTheme.Light),
            signedOut)));
    }

    private static Task OpenAsync(string route) => Current.GoToAsync(Routes.Absolute(route));
}

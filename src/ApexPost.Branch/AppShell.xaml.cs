using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The signed-in app: the flyout with its four routes, and the pages that are pushed on top of the list. It creates
/// every page with its ViewModel, and gives the ViewModels the navigation they need as plain functions.
/// </summary>
public partial class AppShell : Shell
{
    private readonly IShipmentDataService _data;

    // Created here and not with its page, because the dashboard sets its filter before the page is first opened.
    private readonly ShipmentsViewModel _shipments;

    public AppShell(IShipmentDataService data, Action signedOut)
    {
        ArgumentNullException.ThrowIfNull(data);
        InitializeComponent();
        _data = data;
        BindingContext = data.User;
        _shipments = new ShipmentsViewModel(data, PushDetailsAsync, openNewShipment: () => OpenAsync(Routes.NewShipment));

        DashboardContent.ContentTemplate = new DataTemplate(() => new DashboardPage(new DashboardViewModel(
            data,
            openShipments: OpenShipmentsAsync,
            openNewShipment: () => OpenAsync(Routes.NewShipment),
            openSettings: () => OpenAsync(Routes.Settings))));
        ShipmentsContent.ContentTemplate = new DataTemplate(() => new ShipmentsPage(_shipments));
        NewShipmentContent.ContentTemplate = new DataTemplate(() => new CreateShipmentPage(new CreateShipmentViewModel(
            data,
            created: async shipment =>
            {
                await OpenShipmentsAsync(null);
                await PushDetailsAsync(shipment);
            },
            close: () => OpenAsync(Routes.Shipments))));
        SettingsContent.ContentTemplate = new DataTemplate(() => new SettingsPage(new SettingsViewModel(
            data,
            ApiAddress.Value,
            isDarkTheme: Application.Current!.UserAppTheme == AppTheme.Dark,
            useDarkTheme: dark => AppThemes.Choose(Application.Current!, dark ? AppTheme.Dark : AppTheme.Light),
            signedOut)));
    }

    // Absolute routes switch between the flyout's pages.
    private static Task OpenAsync(string route) => Current.GoToAsync(Routes.Absolute(route));

    private Task OpenShipmentsAsync(ShipmentStatus? status)
    {
        _shipments.ShowOnly(status);
        return OpenAsync(Routes.Shipments);
    }

    // The stack: list -> details -> edit. Each page loads again when it appears, so going back shows the changes.
    private Task PushDetailsAsync(Shipment shipment) =>
        Navigation.PushAsync(new ShipmentDetailsPage(new ShipmentDetailsViewModel(_data, shipment, PushEditAsync)));

    private Task PushEditAsync(Shipment shipment)
    {
        EditShipmentPage? page = null;
        page = new EditShipmentPage(new EditShipmentViewModel(
            _data,
            shipment,
            // The user may have opened another page from the menu while it was saving. Then there is nothing to close.
            close: () => Navigation.NavigationStack[^1] == page ? Navigation.PopAsync() : Task.CompletedTask,
            deleted: () => Navigation.PopToRootAsync(),
            confirmDelete: trackingNumber => DisplayAlertAsync("Delete shipment", $"Delete {trackingNumber}? This cannot be undone.", "Delete", "Keep")));
        return Navigation.PushAsync(page);
    }
}

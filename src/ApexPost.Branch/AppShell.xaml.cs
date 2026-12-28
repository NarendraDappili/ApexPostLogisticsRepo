using ApexPost.Branch.Services;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The signed-in app: the flyout and its four routes. The service container creates every page with its ViewModel. The
/// header binds to the signed-in user, so each sign-in gets a new Shell, with new pages.
/// </summary>
public partial class AppShell : Shell
{
    public AppShell(IShipmentDataService data, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(data);
        InitializeComponent();
        BindingContext = data.User;

        // Not {DataTemplate views:ShipmentsPage} in the XAML: Shell throws such a page away when the user switches to
        // another menu item, and the list would lose its filter and a half-filled form its text. These are kept.
        DashboardContent.ContentTemplate = new DataTemplate(services.GetRequiredService<DashboardPage>);
        ShipmentsContent.ContentTemplate = new DataTemplate(services.GetRequiredService<ShipmentsPage>);
        NewShipmentContent.ContentTemplate = new DataTemplate(services.GetRequiredService<CreateShipmentPage>);
        SettingsContent.ContentTemplate = new DataTemplate(services.GetRequiredService<SettingsPage>);
    }
}

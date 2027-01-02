using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The application: its resources (App.xaml), its theme, and which of the two roots the window
/// shows: the sign-in page or, once signed in, the Shell.
/// </summary>
public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly IShipmentDataService _data;

    public App(IServiceProvider services, IShipmentDataService data, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(navigation);
        InitializeComponent();
        _services = services;
        _data = data;
        AppThemes.Start(this);
        // Any 401, from any screen, ends here.
        data.SessionExpired += (_, _) => Dispatcher.Dispatch(() => navigation.ShowSignIn(UserMessages.SessionExpired));
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        const string title = "ApexPost Branch";
        // Windows draws the title bar from this, in the app's theme; a phone has none and ignores it.
        var titleBar = new TitleBar { Title = title, HeightRequest = 36 };
        titleBar.SetDynamicResource(VisualElement.BackgroundColorProperty, "Surface");
        titleBar.SetDynamicResource(TitleBar.ForegroundColorProperty, "TextPrimary");

        // Empty until the secure storage has been read, a moment after the splash screen.
        var window = new Window(new ContentPage()) { Title = title, TitleBar = titleBar, MinimumWidth = 360, MinimumHeight = 560 };
        // Android creates the window again after it has closed the screen but not the app: the user is still known then.
        if (_data.User is null) StartAsync(window);
        else window.Page = _services.GetRequiredService<AppShell>();
        return window;
    }

    // "async void", because nothing can wait for it: a page that cannot be built has to stop the app, as it would in CreateWindow.
    private async void StartAsync(Window window)
    {
        // The first launch makes the device id.
        await _services.GetRequiredService<IDeviceIdService>().GetAsync();
        await _data.RestoreSessionAsync();
        window.Page = _data.User is null ? _services.GetRequiredService<SignInPage>() : _services.GetRequiredService<AppShell>();
    }
}

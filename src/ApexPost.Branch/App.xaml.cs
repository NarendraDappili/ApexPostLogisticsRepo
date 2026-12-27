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

    public App(IServiceProvider services, IShipmentDataService data, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(navigation);
        InitializeComponent();
        _services = services;
        // The theme chosen in Settings at an earlier start, or the device's own until the user picks one.
        AppThemes.Apply(this, AppThemes.Chosen(PlatformAppTheme));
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

        // Android creates the window again after it has closed the screen but not the app: stay signed in then.
        Page root = _services.GetRequiredService<IShipmentDataService>().User is null
            ? _services.GetRequiredService<SignInPage>()
            : _services.GetRequiredService<AppShell>();
        return new Window(root) { Title = title, TitleBar = titleBar, MinimumWidth = 360, MinimumHeight = 560 };
    }
}

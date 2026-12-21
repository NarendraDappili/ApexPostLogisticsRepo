using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The application: its resources (App.xaml), its theme, the one data service, and which of the two roots the window
/// shows: the sign-in page or, once signed in, the Shell.
/// </summary>
public partial class App : Application
{
    // The one place that chooses where the data comes from. For the sample data, without a server:
    // new InMemoryShipmentDataService(TimeSpan.FromMilliseconds(400))
    private readonly IShipmentDataService _data = new ApiShipmentDataService(new Uri(ApiAddress.Value));

    public App()
    {
        InitializeComponent();
        // The theme chosen in Settings at an earlier start, or the device's own until the user picks one.
        AppThemes.Apply(this, AppThemes.Chosen(PlatformAppTheme));
        // Any 401, from any screen, ends here.
        _data.SessionExpired += (_, _) => Dispatcher.Dispatch(() => ShowSignIn(UserMessages.SessionExpired));
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        const string title = "ApexPost Branch";
        // Windows draws the title bar from this, in the app's theme; a phone has none and ignores it.
        var titleBar = new TitleBar { Title = title, HeightRequest = 36 };
        titleBar.SetDynamicResource(VisualElement.BackgroundColorProperty, "Surface");
        titleBar.SetDynamicResource(TitleBar.ForegroundColorProperty, "TextPrimary");

        // Android creates the window again after it has closed the screen but not the app: stay signed in then.
        Page root = _data.User is null ? CreateSignInPage(null) : CreateShell();
        return new Window(root) { Title = title, TitleBar = titleBar, MinimumWidth = 360, MinimumHeight = 560 };
    }

    private void ShowSignIn(string? notice) => Windows[0].Page = CreateSignInPage(notice);

    private SignInPage CreateSignInPage(string? notice) =>
        new(new SignInViewModel(_data, signedIn: () => Windows[0].Page = CreateShell(), notice));

    private AppShell CreateShell() => new(_data, signedOut: () => ShowSignIn(null));
}

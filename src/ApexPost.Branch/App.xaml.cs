using ApexPost.Branch.Themes;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>The application: its resources (App.xaml), its theme and its one window.</summary>
public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        // The device's own choice, until the user picks a theme in Settings.
        AppThemes.Apply(this, PlatformAppTheme);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        const string title = "ApexPost Branch";
        // Windows draws the title bar from this, in the app's theme; a phone has none and ignores it.
        var titleBar = new TitleBar { Title = title, HeightRequest = 36 };
        titleBar.SetDynamicResource(VisualElement.BackgroundColorProperty, "Surface");
        titleBar.SetDynamicResource(TitleBar.ForegroundColorProperty, "TextPrimary");

        return new Window(new StartPage()) { Title = title, TitleBar = titleBar, MinimumWidth = 360, MinimumHeight = 560 };
    }
}

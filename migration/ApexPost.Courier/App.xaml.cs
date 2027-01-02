namespace ApexPost.Courier;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();

        // The legacy app had light colours only. Without this, a device in dark mode would put light text on white cards.
        UserAppTheme = AppTheme.Light;
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new AppShell()) { Title = "ApexPost Courier" };
}

namespace ApexPost.Branch.WinUI;

/// <summary>The Windows entry point: starts WinUI, which then starts the shared MAUI app.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

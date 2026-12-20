using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>The application: its resources (App.xaml) and its one window.</summary>
public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new StartPage()) { Title = "ApexPost Branch" };
}

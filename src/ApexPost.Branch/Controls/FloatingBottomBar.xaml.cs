using ApexPost.Branch.Navigation;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.Controls;

/// <summary>
/// The app's own bar for the three main pages and the Scan action; it is not a Shell TabBar. Each page says which route it is
/// (<c>ActiveRoute</c>): that item is highlighted, and tapping it does not navigate again.
/// </summary>
public partial class FloatingBottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty =
        BindableProperty.Create(nameof(ActiveRoute), typeof(string), typeof(FloatingBottomBar), string.Empty);

    public FloatingBottomBar()
    {
        InitializeComponent();
    }

    private bool CanNavigate(string? route) => route is not null && route != ActiveRoute;

    [RelayCommand(CanExecute = nameof(CanNavigate))]
    private static Task NavigateAsync(string route) => GoToAsync(Routes.Absolute(route));

    [RelayCommand]
    private static Task ScanAsync() =>
        GoToAsync(Routes.Scanner.With(RouteParameters.Purpose, nameof(Models.ScanPurpose.Find).ToLowerInvariant()));

    /// <summary>A command runs as "async void", so an error must not leave it: the user stays on this page and can tap again.</summary>
    private static async Task GoToAsync(string uri)
    {
        try
        {
            await Shell.Current.GoToAsync(uri);
        }
        catch (Exception unexpected)
        {
            System.Diagnostics.Debug.WriteLine(unexpected);
        }
    }

    /// <summary>The route of the page the bar is on, from <see cref="Routes"/>.</summary>
    public string ActiveRoute
    {
        get => (string)GetValue(ActiveRouteProperty);
        set => SetValue(ActiveRouteProperty, value);
    }
}

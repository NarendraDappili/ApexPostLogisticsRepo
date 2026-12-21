using System.Windows.Input;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Navigation;

namespace ApexPost.Branch.Controls;

/// <summary>
/// The app's own bar for the three main pages; it is not a Shell TabBar. Each page says which route it is
/// (<c>ActiveRoute</c>): that item is highlighted, and tapping it does not navigate again.
/// </summary>
public partial class FloatingBottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty =
        BindableProperty.Create(nameof(ActiveRoute), typeof(string), typeof(FloatingBottomBar), string.Empty);

    public FloatingBottomBar()
    {
        // Before InitializeComponent, because the XAML binds to it.
        NavigateCommand = new AsyncRelayCommand(
            route => NavigateAsync((string)route!),
            route => route is string target && target != ActiveRoute);
        InitializeComponent();
    }

    /// <summary>A command runs as "async void", so an error must not leave it: the user stays on this page and can tap again.</summary>
    private static async Task NavigateAsync(string route)
    {
        try
        {
            await Shell.Current.GoToAsync(Routes.Absolute(route));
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

    public ICommand NavigateCommand { get; }
}

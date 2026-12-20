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
            route => Shell.Current.GoToAsync(Routes.Absolute((string)route!)),
            route => route is string target && target != ActiveRoute);
        InitializeComponent();
    }

    /// <summary>The route of the page the bar is on, from <see cref="Routes"/>.</summary>
    public string ActiveRoute
    {
        get => (string)GetValue(ActiveRouteProperty);
        set => SetValue(ActiveRouteProperty, value);
    }

    public ICommand NavigateCommand { get; }
}

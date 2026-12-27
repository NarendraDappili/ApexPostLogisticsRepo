using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The settings: the theme, the API address in use and signing out. It makes no call to the back end.</summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IThemeService _theme;
    private readonly ILocationService _location;

    public SettingsViewModel(IShipmentDataService data, INavigationService navigation, IThemeService theme, ILocationService location)
        : base(data, navigation)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(location);
        _theme = theme;
        _location = location;
        GpsAccuracy = location.Accuracy;
        Theme = theme.Mode;
    }

    public string ApiAddress { get; } = Services.ApiAddress.Value;

    public string? UserName => Data.User?.UserName;

    /// <summary>System, Light or Dark. Bound two ways to the options; choosing one repaints the app at once.</summary>
    [ObservableProperty]
    public partial ThemeMode Theme { get; set; }

    partial void OnThemeChanged(ThemeMode value) => _theme.Use(value);

    /// <summary>Medium finds a position sooner, High finds a more exact one.</summary>
    [ObservableProperty]
    public partial GeolocationAccuracy GpsAccuracy { get; set; }

    partial void OnGpsAccuracyChanged(GeolocationAccuracy value) => _location.Accuracy = value;

    [RelayCommand]
    private void SignOut()
    {
        Data.SignOut();
        Navigation.ShowSignIn();
    }
}

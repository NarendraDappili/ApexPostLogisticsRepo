using System.Globalization;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The settings: the theme, the API address in use, the device id and signing out. It makes no call to the back end.</summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IThemeService _theme;
    private readonly ILocationService _location;
    private readonly IDispatchBagStore _bags;

    public SettingsViewModel(
        IShipmentDataService data, INavigationService navigation, IThemeService theme, ILocationService location, IDispatchBagStore bags, IDeviceIdService device)
        : base(data, navigation)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(bags);
        ArgumentNullException.ThrowIfNull(device);
        _theme = theme;
        _bags = bags;
        BagLimit = bags.Limit.ToString(CultureInfo.InvariantCulture);
        _location = location;
        GpsAccuracy = location.Accuracy;
        Theme = theme.Mode;
        _ = GuardAsync(async () => DeviceIdEnding = (await device.GetAsync()).ToString()[^6..]);
    }

#if SAMPLE_DATA
    public string ApiAddress { get; } = "Not used: sample data on this device";
#else
    public string ApiAddress { get; } = Services.ApiAddress.Value;
#endif

    public string? UserName => Data.User?.UserName;

    /// <summary>The last six characters of the device id: enough to find this device's rows, and not the whole id.</summary>
    [ObservableProperty]
    public partial string? DeviceIdEnding { get; private set; }

    /// <summary>System, Light or Dark. Bound two ways to the options; choosing one repaints the app at once.</summary>
    [ObservableProperty]
    public partial ThemeMode Theme { get; set; }

    partial void OnThemeChanged(ThemeMode value) => _theme.Use(value);

    /// <summary>Medium finds a position sooner, High finds a more exact one.</summary>
    [ObservableProperty]
    public partial GeolocationAccuracy GpsAccuracy { get; set; }

    partial void OnGpsAccuracyChanged(GeolocationAccuracy value) => _location.Accuracy = value;

    /// <summary>How many parcels a dispatch bag may hold, as typed. A number that cannot be right is marked and not saved.</summary>
    [ObservableProperty]
    public partial string BagLimit { get; set; }

    partial void OnBagLimitChanged(string value)
    {
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var limit) && limit is >= 1 and <= 100) _bags.Limit = limit;
    }

    [RelayCommand]
    private void SignOut()
    {
        Data.SignOut();
        Navigation.ShowSignIn();
    }
}

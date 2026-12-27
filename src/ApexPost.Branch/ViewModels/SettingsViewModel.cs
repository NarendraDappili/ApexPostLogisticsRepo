using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.Themes;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The settings: the theme, the API address in use and signing out. It makes no call to the back end.</summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IThemeService _theme;
    private bool _isDarkTheme;

    public SettingsViewModel(IShipmentDataService data, INavigationService navigation, IThemeService theme)
        : base(data, navigation)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _theme = theme;
        _isDarkTheme = theme.IsDark;
    }

    public string ApiAddress { get; } = Services.ApiAddress.Value;

    public string? UserName => Data.User?.UserName;

    /// <summary>
    /// Bound two ways to the switch; changing it repaints the app at once. It is not a generated property, because
    /// setting its first value in the constructor would then already count as the user's choice and be saved.
    /// </summary>
    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set
        {
            if (SetProperty(ref _isDarkTheme, value)) _theme.Use(value);
        }
    }

    [RelayCommand]
    private void SignOut()
    {
        Data.SignOut();
        Navigation.ShowSignIn();
    }
}

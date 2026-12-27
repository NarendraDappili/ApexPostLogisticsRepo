using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The settings: the theme, the API address in use and signing out. It makes no call to the back end.</summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly Action<bool> _useDarkTheme;
    private readonly Action _signedOut;
    private bool _isDarkTheme;

    public SettingsViewModel(IShipmentDataService data, string apiAddress, bool isDarkTheme, Action<bool> useDarkTheme, Action signedOut)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(useDarkTheme);
        ArgumentNullException.ThrowIfNull(signedOut);
        _useDarkTheme = useDarkTheme;
        _signedOut = signedOut;
        _isDarkTheme = isDarkTheme;
        ApiAddress = apiAddress;
    }

    public string ApiAddress { get; }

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
            if (SetProperty(ref _isDarkTheme, value)) _useDarkTheme(value);
        }
    }

    [RelayCommand]
    private void SignOut()
    {
        Data.SignOut();
        _signedOut();
    }
}

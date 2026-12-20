using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The settings: the theme, the API address in use and signing out. It makes no call to the back end.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly Action<bool> _useDarkTheme;
    private bool _isDarkTheme;

    public SettingsViewModel(IShipmentDataService data, string apiAddress, bool isDarkTheme, Action<bool> useDarkTheme, Action signedOut)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(useDarkTheme);
        ArgumentNullException.ThrowIfNull(signedOut);
        _useDarkTheme = useDarkTheme;
        _isDarkTheme = isDarkTheme;
        ApiAddress = apiAddress;
        SignOutCommand = new RelayCommand(() =>
        {
            Data.SignOut();
            signedOut();
        });
    }

    public RelayCommand SignOutCommand { get; }

    public string ApiAddress { get; }

    public string? UserName => Data.User?.UserName;

    /// <summary>Bound two ways to the switch; changing it repaints the app at once.</summary>
    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set
        {
            if (SetProperty(ref _isDarkTheme, value)) _useDarkTheme(value);
        }
    }
}

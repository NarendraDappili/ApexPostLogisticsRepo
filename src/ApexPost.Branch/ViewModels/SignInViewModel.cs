using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The sign-in page. Sign in is possible once both fields are filled; the API decides whether they are right.</summary>
public sealed partial class SignInViewModel(IShipmentDataService data, INavigationService navigation) : ViewModelBase(data, navigation)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string UserName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string Password { get; set; } = string.Empty;

    /// <summary>Why the user is here again, such as "Session expired", or null.</summary>
    [ObservableProperty]
    public partial string? Notice { get; set; }
#if SAMPLE_DATA
        = "Sample data, no server. Any user name and password will do.";
#endif

    protected override IRelayCommand[] WaitingCommands => [SignInCommand];

    private bool CanSignIn => IsIdle && !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private Task SignInAsync() => RunAsync(CheckAsync);

    private async Task CheckAsync()
    {
        Notice = null;
        await Data.SignInAsync(UserName.Trim(), Password);
        Password = string.Empty;
        Navigation.ShowApp();
    }
}

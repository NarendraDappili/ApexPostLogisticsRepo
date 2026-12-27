using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The sign-in page. Sign in is possible once both fields are filled; the API decides whether they are right.</summary>
public sealed partial class SignInViewModel : ViewModelBase
{
    private readonly Action _signedIn;

    /// <param name="data">The back end.</param>
    /// <param name="signedIn">Called after a successful sign-in; App opens the Shell.</param>
    /// <param name="notice">Why the user is here again, such as "Session expired", or null.</param>
    public SignInViewModel(IShipmentDataService data, Action signedIn, string? notice = null)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(signedIn);
        _signedIn = signedIn;
        Notice = notice;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string UserName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? Notice { get; private set; }

    protected override IRelayCommand[] WaitingCommands => [SignInCommand];

    private bool CanSignIn => IsIdle && !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private Task SignInAsync() => RunAsync(CheckAsync);

    private async Task CheckAsync()
    {
        Notice = null;
        await Data.SignInAsync(UserName.Trim(), Password);
        Password = string.Empty;
        _signedIn();
    }
}

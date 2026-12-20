using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The sign-in page. Sign in is possible once both fields are filled; the API decides whether they are right.</summary>
public sealed class SignInViewModel : ViewModelBase
{
    private readonly Action _signedIn;
    private string _userName = string.Empty;
    private string _password = string.Empty;
    private string? _notice;

    /// <param name="data">The back end.</param>
    /// <param name="signedIn">Called after a successful sign-in; App opens the Shell.</param>
    /// <param name="notice">Why the user is here again, such as "Session expired", or null.</param>
    public SignInViewModel(IShipmentDataService data, Action signedIn, string? notice = null)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(signedIn);
        _signedIn = signedIn;
        _notice = notice;
        SignInCommand = CreateCommand(SignInAsync, () => !string.IsNullOrWhiteSpace(UserName) && Password.Length > 0);
    }

    public AsyncRelayCommand SignInCommand { get; }

    public string UserName
    {
        get => _userName;
        set
        {
            if (SetProperty(ref _userName, value ?? string.Empty)) RefreshCommands();
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value ?? string.Empty)) RefreshCommands();
        }
    }

    public string? Notice
    {
        get => _notice;
        private set => SetProperty(ref _notice, value);
    }

    private async Task SignInAsync()
    {
        Notice = null;
        await Data.SignInAsync(UserName.Trim(), Password);
        Password = string.Empty;
        _signedIn();
    }
}

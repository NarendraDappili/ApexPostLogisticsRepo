using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class SignInPage : ContentPage
{
    public SignInPage(SignInViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    /// <summary>For the navigation, which gives it the reason why the user has to sign in again.</summary>
    public SignInViewModel ViewModel => (SignInViewModel)BindingContext;

    /// <summary>Visual only: the keyboard's Next key moves to the password.</summary>
    private void OnUserNameCompleted(object? sender, EventArgs e) => PasswordEntry.Focus();
}

using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class SignInPage : ContentPage
{
    public SignInPage(SignInViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    /// <summary>Visual only: the keyboard's Next key moves to the password.</summary>
    private void OnUserNameCompleted(object? sender, EventArgs e) => PasswordEntry.Focus();
}

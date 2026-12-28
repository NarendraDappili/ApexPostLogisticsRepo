using ApexPost.Branch.Views;

namespace ApexPost.Branch.Navigation;

/// <summary>The ViewModels' navigation, through Shell. (The bottom bar is a control, so it calls Shell itself.)</summary>
public sealed class ShellNavigationService(IServiceProvider services) : INavigationService
{
    public Task GoToAsync(string uri) => Shell.Current.GoToAsync(uri);

    // ShellNavigationQueryParameters are for one navigation only; a plain dictionary would be applied again on going back.
    public Task GoToAsync(string uri, string parameter, object value) =>
        Shell.Current.GoToAsync(uri, new ShellNavigationQueryParameters { [parameter] = value });

    public Task LeaveAsync(string from, string uri = Routes.Back) => IsOn(from) ? GoToAsync(uri) : Task.CompletedTask;

    public Task ReturnAsync(string from, string parameter, object value) =>
        IsOn(from) ? GoToAsync(Routes.Back, parameter, value) : Task.CompletedTask;

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
        Shell.Current.DisplayAlertAsync(title, message, accept, cancel);

    public void ShowApp() => Show(services.GetRequiredService<AppShell>());

    public void ShowSignIn(string? notice = null)
    {
        var page = services.GetRequiredService<SignInPage>();
        if (notice is not null) page.ViewModel.Notice = notice;
        Show(page);
    }

    private static void Show(Page root) => Application.Current!.Windows[0].Page = root;

    /// <summary>Whether the page on top is the one of this route: the last part of, say, "//shipments/shipment-details".</summary>
    private static bool IsOn(string route) =>
        Shell.Current?.CurrentState.Location.OriginalString.Split('?')[0].TrimEnd('/').Split('/')[^1] == route;
}

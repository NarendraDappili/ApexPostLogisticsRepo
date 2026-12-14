using ApexPost.Admin.Security;
using ApexPost.Client;
using Microsoft.AspNetCore.Components;

namespace ApexPost.Admin.Components;

/// <summary>
/// The base of every page that calls the API. A 401 means the admin's token expired or was refused while the page was
/// open: the page goes to /session-expired, which signs out and shows the sign-in page with "Your session has expired",
/// coming back to this page afterwards (ADMIN-PANEL.md).
/// </summary>
public abstract class AdminPage : ComponentBase
{
    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    /// <summary>Runs an API call; on a 401 it leaves for the sign-in page and returns the default value.</summary>
    protected async Task<T?> CallApiAsync<T>(Func<CancellationToken, Task<T>> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        try
        {
            return await call(CancellationToken.None);
        }
        catch (ApexPostApiException unauthorized) when (unauthorized.StatusCode == 401)
        {
            var here = "/" + Navigation.ToBaseRelativePath(Navigation.Uri);
            Navigation.NavigateTo($"{AdminAuthentication.SessionExpiredPath}?returnUrl={Uri.EscapeDataString(ReturnUrls.Local(here))}", forceLoad: true);
            return default;
        }
    }
}

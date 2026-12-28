namespace ApexPost.Branch.Navigation;

/// <summary>How a ViewModel moves through the app: by route, without knowing a page or the Shell.</summary>
public interface INavigationService
{
    /// <summary>Opens a route, such as "shipment-details?trackingNumber=APX-12345678" or "//shipments".</summary>
    Task GoToAsync(string uri);

    /// <summary>Opens a route and gives its ViewModel an object. The object is delivered once and not kept.</summary>
    Task GoToAsync(string uri, string parameter, object value);

    /// <summary>
    /// Leaves the page of <paramref name="from"/> for a relative route: "..", "../.." or "../route". Does nothing when the
    /// user has already gone somewhere else, for example through the menu while a save was still running.
    /// </summary>
    Task LeaveAsync(string from, string uri = Routes.Back);

    /// <summary>Goes one page back from <paramref name="from"/> and gives that page's ViewModel a result.</summary>
    Task ReturnAsync(string from, string parameter, object value);

    /// <summary>Asks a question; true when the user chooses <paramref name="accept"/>.</summary>
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);

    /// <summary>The window shows the signed-in app: the Shell, new for each sign-in.</summary>
    void ShowApp();

    /// <summary>The window shows the sign-in page, with the reason when there is one.</summary>
    void ShowSignIn(string? notice = null);
}

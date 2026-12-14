namespace ApexPost.Admin.Security;

/// <summary>
/// Where to go after signing in. Only a path on this site is followed; anything else, such as https://evil.example or
/// //evil.example, sends the admin to the home page, so the sign-in page cannot be used as an open redirect.
/// </summary>
internal static class ReturnUrls
{
    public const string Home = "/";

    public static string Local(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)) return Home;
        // A single leading slash, and not // or /\ (which browsers read as another host), and no control characters.
        var local = returnUrl[0] == '/'
            && (returnUrl.Length == 1 || (returnUrl[1] != '/' && returnUrl[1] != '\\'))
            && !returnUrl.Any(char.IsControl);
        return local ? returnUrl : Home;
    }

    /// <summary>The sign-in page, coming back to <paramref name="returnUrl"/> afterwards.</summary>
    public static string LoginFor(string? returnUrl, bool expired = false)
    {
        var target = Local(returnUrl);
        var query = target == Home ? string.Empty : "returnUrl=" + Uri.EscapeDataString(target);
        if (expired) query = query.Length == 0 ? "expired=true" : query + "&expired=true";
        return query.Length == 0 ? "/login" : "/login?" + query;
    }
}

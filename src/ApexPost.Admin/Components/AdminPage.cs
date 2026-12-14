using ApexPost.Admin.Api;
using ApexPost.Admin.Security;
using ApexPost.Client;
using Microsoft.AspNetCore.Components;

namespace ApexPost.Admin.Components;

/// <summary>
/// The base of every page that calls the API. Every call goes through <see cref="CallApiAsync{T}"/>:
/// <list type="bullet">
/// <item>A 401 means the admin's token expired or was refused while the page was open. The page goes to
/// /session-expired, which signs out and shows the sign-in page with "Your session has expired", coming back to this
/// page afterwards (ADMIN-PANEL.md).</item>
/// <item>Any other API or network failure becomes <see cref="Error"/>, which the page shows with
/// <c>ApiErrorAlert</c>: validation errors per field, and 403, 404, 409 and 5xx in plain words.</item>
/// <item>Leaving the page cancels its calls.</item>
/// </list>
/// </summary>
public abstract partial class AdminPage : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _leaving = new();

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private ILogger<AdminPage> Logger { get; set; } = default!;

    /// <summary>The last call's failure, or null if it succeeded.</summary>
    protected ApiError? Error { get; set; }

    /// <summary>Runs an API call. On a failure it sets <see cref="Error"/> (or leaves on a 401) and returns the default value.</summary>
    protected async Task<T?> CallApiAsync<T>(Func<CancellationToken, Task<T>> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Error = null;
        try
        {
            return await call(_leaving.Token);
        }
        catch (ApexPostApiException unauthorized) when (unauthorized.StatusCode == 401)
        {
            var here = "/" + Navigation.ToBaseRelativePath(Navigation.Uri);
            Navigation.NavigateTo($"{AdminAuthentication.SessionExpiredPath}?returnUrl={Uri.EscapeDataString(ReturnUrls.Local(here))}", forceLoad: true);
        }
        catch (OperationCanceledException) when (_leaving.IsCancellationRequested)
        {
            // The admin left the page; nobody is waiting for the answer.
        }
        catch (Exception exception) when (ApiError.From(exception) is { } error)
        {
            Error = error;
            if (error.Status is null or >= 500) LogApiFailed(Logger, error.Status, error.TraceId, exception);
        }

        return default;
    }

    /// <summary>Runs an API call that returns nothing. True if it succeeded.</summary>
    protected async Task<bool> CallApiAsync(Func<CancellationToken, Task> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        return await CallApiAsync(async cancellationToken =>
        {
            await call(cancellationToken);
            return true;
        });
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing) return;
        _leaving.Cancel();
        _leaving.Dispose();
    }

    // Only failures the admin cannot fix are logged; a refused form or a 404 is the API doing its job.
    [LoggerMessage(Level = LogLevel.Warning, Message = "An API call from the admin panel failed with {StatusCode}, reference {TraceId}")]
    private static partial void LogApiFailed(ILogger logger, int? statusCode, string? traceId, Exception exception);
}

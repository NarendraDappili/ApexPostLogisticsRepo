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
/// A page reads what it shows on opening through <see cref="ReadApiOnceAsync{T}"/>, so that read reaches the API once
/// and not twice (DEBUGGING-LOG.md investigation 2).
/// </summary>
public abstract partial class AdminPage : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _leaving = new();
    private readonly Dictionary<string, object> _answersToPass = new(StringComparer.Ordinal);
    private readonly List<PersistingComponentStateSubscription> _passing = [];

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private ILogger<AdminPage> Logger { get; set; } = default!;

    [Inject]
    private PersistentComponentState PrerenderedAnswers { get; set; } = default!;

    /// <summary>The last call's failure, or null if it succeeded.</summary>
    protected ApiError? Error { get; set; }

    /// <summary>
    /// An API read for what the page shows when it opens. An interactive page opened by its address renders twice:
    /// once on the server for the first response (prerendering), then again when the browser's circuit starts. The
    /// prerender's answer is written into the page under <paramref name="key"/> and the second render takes it back,
    /// so the API is asked once. Taking removes it, so a later reload, retry or refresh asks the API again. A failure
    /// is not passed on: the second render asks again. The key must be unique on the page and name what was read.
    /// </summary>
    protected async Task<T?> ReadApiOnceAsync<T>(string key, Func<CancellationToken, Task<T>> read)
        where T : class
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(read);
        if (PrerenderedAnswers.TryTakeFromJson<T>(key, out var passed) && passed is not null)
        {
            Error = null;
            return passed;
        }

        var answer = await CallApiAsync(read);
        if (answer is not null) PassOn(key, answer);
        return answer;
    }

    // One subscription per key, writing the key's latest answer when the prerendered page is finished.
    private void PassOn<T>(string key, T answer)
        where T : class
    {
        var first = !_answersToPass.ContainsKey(key);
        _answersToPass[key] = answer;
        if (!first) return;
        _passing.Add(PrerenderedAnswers.RegisterOnPersisting(() =>
        {
            PrerenderedAnswers.PersistAsJson(key, (T)_answersToPass[key]);
            return Task.CompletedTask;
        }));
    }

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
        foreach (var subscription in _passing) subscription.Dispose();
        _leaving.Cancel();
        _leaving.Dispose();
    }

    // Only failures the admin cannot fix are logged; a refused form or a 404 is the API doing its job.
    [LoggerMessage(Level = LogLevel.Warning, Message = "An API call from the admin panel failed with {StatusCode}, reference {TraceId}")]
    private static partial void LogApiFailed(ILogger logger, int? statusCode, string? traceId, Exception exception);
}

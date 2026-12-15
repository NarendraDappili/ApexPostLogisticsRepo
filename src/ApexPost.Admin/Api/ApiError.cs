using System.Text.Json;
using ApexPost.Client;

namespace ApexPost.Admin.Api;

/// <summary>
/// An API failure as the admin sees it: a short title in plain words, the API's own explanation where it has one, the
/// errors of each field for a refused form, and the reference (trace ID) to quote when reporting it.
/// <para>
/// The API answers every error with ProblemDetails, and a refused form with ValidationProblemDetails keyed by the JSON
/// field names (API-NOTES.md). A 401 never gets here: <see cref="Components.AdminPage"/> ends the session instead.
/// A 5xx shows no server detail, only the reference.
/// </para>
/// </summary>
public sealed record ApiError(int? Status, string Title, string? Detail, string? TraceId, IReadOnlyDictionary<string, string[]> FieldErrors)
{
    public const string Invalid = "Some details need correcting.";
    public const string Forbidden = "Your account is not allowed to do this.";
    public const string NotFound = "Not found.";
    public const string Conflict = "This change conflicts with the shipment's current state.";
    public const string ServerError = "The API could not complete the request.";
    public const string Unreachable = "The ApexPost API cannot be reached.";
    public const string UnreachableDetail = "Nothing was changed. Check your connection and try again in a moment.";

    private static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors = new Dictionary<string, string[]>();

    /// <summary>The error for an exception from an API call, or null if it is not an API or network failure.</summary>
    public static ApiError? From(Exception exception) => exception switch
    {
        ApexPostApiException<ValidationProblemDetails> invalid => new(
            invalid.StatusCode,
            Invalid,
            invalid.Result?.Detail,
            TraceIdOf(invalid.Result?.AdditionalProperties),
            invalid.Result?.Errors?.ToDictionary(error => error.Key, error => error.Value.ToArray(), StringComparer.OrdinalIgnoreCase) ?? NoFieldErrors),
        ApexPostApiException<ProblemDetails> problem => ForStatus(problem.StatusCode, problem.Result?.Detail, TraceIdOf(problem.Result?.AdditionalProperties)),
        ApexPostApiException other => ForStatus(other.StatusCode, null, null),
        HttpRequestException or TimeoutException => new(null, Unreachable, UnreachableDetail, null, NoFieldErrors),
        // HttpClient reports its own timeout as a cancellation; a cancelled page is handled before this.
        TaskCanceledException => new(null, Unreachable, UnreachableDetail, null, NoFieldErrors),
        _ => null,
    };

    /// <summary>Whether the API's own explanation is worth showing: it is, except for a server error.</summary>
    public bool IsServerError => Status is >= 500;

    private static ApiError ForStatus(int status, string? detail, string? traceId) => status switch
    {
        400 or 422 => new(status, Invalid, detail, traceId, NoFieldErrors),
        403 => new(status, Forbidden, detail ?? "Only some roles may make this change.", traceId, NoFieldErrors),
        404 => new(status, NotFound, detail, traceId, NoFieldErrors),
        409 => new(status, Conflict, detail, traceId, NoFieldErrors),
        // The server's detail is not shown: the reference is enough to find it in the API's logs.
        >= 500 => new(status, ServerError, "Try again. If it keeps happening, report the reference below.", traceId, NoFieldErrors),
        _ => new(status, $"The API refused the request ({status}).", detail, traceId, NoFieldErrors),
    };

    private static string? TraceIdOf(IDictionary<string, object>? extensions) =>
        extensions is not null && extensions.TryGetValue("traceId", out var value) ? value switch
        {
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            string text => text,
            _ => null,
        } : null;
}

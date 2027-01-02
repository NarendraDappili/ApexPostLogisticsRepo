using System.Net;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>Turns a failed API call into the app's own <see cref="DataServiceException"/>, one kind per status code.</summary>
internal static class ApiErrors
{
    private static readonly string[] FormFields =
    [
        ApiFields.TrackingNumber,
        ApiFields.RecipientName,
        ApiFields.RecipientPhone,
        ApiFields.RecipientAddress,
        ApiFields.City,
        ApiFields.WeightKg,
        ApiFields.Status,
    ];

    /// <summary>The app's exception for a failed call, or null for anything else, which is a mistake in the app.</summary>
    public static DataServiceException? From(Exception exception) => exception switch
    {
        // The app's own: there was no token to send (AuthTokenHandler), or it could not be stored (TokenStorageService).
        DataServiceException own => own,
        ApexPostApiException<ValidationProblemDetails> invalid => Invalid(invalid),
        ApexPostApiException<ProblemDetails> problem => new DataServiceException(KindOf(problem.StatusCode), problem.Result?.Detail, innerException: problem),
        // The 409 of a status change has its own type, because it can carry the stored shipment.
        ApexPostApiException<ShipmentConflictProblemDetails> conflict => new DataServiceException(KindOf(conflict.StatusCode), conflict.Result?.Detail, innerException: conflict),
        ApexPostApiException other => new DataServiceException(KindOf(other.StatusCode), innerException: other),
        // No connection, or no answer in time: HttpClient reports its time-out as a cancelled task. Android's own HTTP
        // stack reports a refused connection as a WebException.
        HttpRequestException or TaskCanceledException or WebException => new DataServiceException(DataServiceError.Unreachable, innerException: exception),
        _ => null,
    };

    private static DataServiceError KindOf(int status) => status switch
    {
        400 => DataServiceError.Invalid,
        401 => DataServiceError.SessionExpired,
        403 => DataServiceError.Forbidden,
        404 => DataServiceError.NotFound,
        409 => DataServiceError.Conflict,
        429 => DataServiceError.TooManyAttempts,
        _ => DataServiceError.ServerProblem,
    };

    /// <summary>
    /// A 400: one message per field of the form. The API names a value it could not read by its JSON path, "$.weightKg".
    /// A message about anything that is not a field is shown as it is, so that no refusal is silent.
    /// </summary>
    private static DataServiceException Invalid(ApexPostApiException<ValidationProblemDetails> exception)
    {
        var messages = (exception.Result?.Errors ?? new Dictionary<string, ICollection<string>>())
            .Where(error => error.Value.Count > 0)
            .Select(error => (Field: error.Key.Replace("$.", string.Empty, StringComparison.Ordinal), Message: error.Value.First()))
            .ToLookup(error => FormFields.Contains(error.Field, StringComparer.OrdinalIgnoreCase));

        return new DataServiceException(
            DataServiceError.Invalid,
            messages[false].Select(error => error.Message).FirstOrDefault() ?? exception.Result?.Detail,
            messages[true].DistinctBy(error => error.Field, StringComparer.OrdinalIgnoreCase).ToDictionary(error => error.Field, error => error.Message, StringComparer.OrdinalIgnoreCase),
            exception);
    }
}

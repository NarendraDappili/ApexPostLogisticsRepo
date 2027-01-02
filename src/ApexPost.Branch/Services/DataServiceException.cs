namespace ApexPost.Branch.Services;

/// <summary>Why a request to the back end failed.</summary>
public enum DataServiceError
{
    /// <summary>400: the fields named in <see cref="DataServiceException.FieldErrors"/> need correcting.</summary>
    Invalid,

    /// <summary>401 on signing in: the user name or password is wrong.</summary>
    SignInRefused,

    /// <summary>401 on any other request: the session has ended.</summary>
    SessionExpired,

    /// <summary>403: the user's role does not allow this.</summary>
    Forbidden,

    /// <summary>404: the shipment does not exist.</summary>
    NotFound,

    /// <summary>409: the shipment's current state does not allow this, or the tracking number is taken.</summary>
    Conflict,

    /// <summary>429: too many sign-in attempts.</summary>
    TooManyAttempts,

    /// <summary>No answer: no network, the server is down, or it took too long.</summary>
    Unreachable,

    /// <summary>The device's secure storage does not work, so the session cannot be kept.</summary>
    StorageFailed,

    /// <summary>5xx, or an answer the app does not know.</summary>
    ServerProblem,
}

/// <summary>
/// The one exception of <see cref="IShipmentDataService"/>: what went wrong, the back end's own explanation if it gave
/// one, and its messages per field, keyed by the API's field names (<see cref="ApiFields"/>).
/// </summary>
public sealed class DataServiceException(
    DataServiceError error,
    string? detail = null,
    IReadOnlyDictionary<string, string>? fieldErrors = null,
    Exception? innerException = null)
    : Exception(detail ?? error.ToString(), innerException)
{
    private static readonly Dictionary<string, string> NoFieldErrors = [];

    public DataServiceError Error { get; } = error;

    public string? Detail { get; } = detail;

    public IReadOnlyDictionary<string, string> FieldErrors { get; } = fieldErrors ?? NoFieldErrors;
}

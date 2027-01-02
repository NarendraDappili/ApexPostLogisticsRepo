using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Every failure of the back end in words for the user. The only place these texts are written.</summary>
public static class UserMessages
{
    /// <summary>The API's field names as the user knows them.</summary>
    private static readonly Dictionary<string, string> Labels = new()
    {
        [ApiFields.TrackingNumber] = "Tracking number",
        [ApiFields.RecipientName] = "Name",
        [ApiFields.RecipientPhone] = "Phone",
        [ApiFields.RecipientAddress] = "Address",
        [ApiFields.City] = "City",
        [ApiFields.WeightKg] = "Weight",
        [ApiFields.Status] = "Status",
    };

    public const string SessionExpired = "Session expired. Please sign in again.";
    public const string Unexpected = "Something went wrong in the app. Please try again.";

    /// <summary>Why the scanner has no camera, or null when it has one.</summary>
    public static string? ForCamera(AccessState state) => state switch
    {
        AccessState.Denied => "The app needs the camera to read a label. Allow it, or enter the number below.",
        AccessState.DeniedPermanently => "The camera is turned off for this app. Turn it on in the settings, or enter the number below.",
        AccessState.NotAvailable => "The camera scanner is not available on this device. Enter the number below.",
        _ => null,
    };

    public const string BagFull = "The bag is full. Close it, or raise the limit in Settings.";
    public const string NoTrackingNumber = "This code is not a tracking number.";
    public const string PhotoFailed = "This photo cannot be used. Please take or choose another one.";

    /// <summary>Why no photo can be taken, or null.</summary>
    public static string? ForPhoto(AccessState state) => state switch
    {
        AccessState.Denied => "The app needs the camera to photograph the parcel. Allow it, or save the intake without a photo.",
        AccessState.DeniedPermanently => "The camera is turned off for this app. Turn it on in the settings, or save the intake without a photo.",
        _ => null,
    };

    /// <summary>Why the app may not read the location, or null.</summary>
    public static string? ForLocation(AccessState state) => state switch
    {
        AccessState.Denied => "The app needs the location to show where the parcel was received. Allow it, or save without it.",
        AccessState.DeniedPermanently => "The location is turned off for this app. Turn it on in the settings, or save without it.",
        _ => null,
    };

    /// <summary>Why the device found no position, or null.</summary>
    public static string? ForLocation(LocationProblem problem) => problem switch
    {
        LocationProblem.TurnedOff => "Location is turned off on this device. Turn it on and try again, or save without it.",
        LocationProblem.TimedOut => "No position was found in time. Try again near a window, or save without it.",
        LocationProblem.NotAvailable => "This device cannot tell its location. Save without it.",
        _ => null,
    };

    /// <summary>Why the branch finder may not read the location, or null. Its list then stays in alphabetical order.</summary>
    public static string? ForFinder(AccessState state) => state switch
    {
        AccessState.Denied => "The app needs the location to show which branch is nearest. Allow it, or look for a branch in the list.",
        AccessState.DeniedPermanently => "The location is turned off for this app. Turn it on in the settings, or look for a branch in the list.",
        _ => null,
    };

    /// <summary>Why the branch finder got no position, or null.</summary>
    public static string? ForFinder(LocationProblem problem) => problem switch
    {
        LocationProblem.TurnedOff => "Location is turned off on this device. Turn it on and try again, or look for a branch in the list.",
        LocationProblem.TimedOut => "Your position was not found in time. Try again near a window, or look for a branch in the list.",
        LocationProblem.NotAvailable => "This device cannot tell its location. Look for a branch in the list.",
        _ => null,
    };

    /// <summary>The text of the button that can change a refusal, or null when nothing can.</summary>
    public static string? ActionFor(AccessState state) => state switch
    {
        AccessState.Denied => "Allow",
        AccessState.DeniedPermanently => "Open settings",
        _ => null,
    };

    public static string For(DataServiceException failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return failure.Error switch
        {
            DataServiceError.Invalid => failure.FieldErrors.Count > 0 ? "Please correct the marked fields." : failure.Detail ?? "The details are not valid.",
            DataServiceError.SignInRefused => "The user name or password is incorrect.",
            DataServiceError.SessionExpired => SessionExpired,
            DataServiceError.Forbidden => "You don't have permission to do this.",
            DataServiceError.NotFound => "Shipment not found.",
            // The API says exactly what the conflict is, so its own text is shown.
            DataServiceError.Conflict => failure.Detail ?? "The shipment has changed. Open it again and retry.",
            DataServiceError.TooManyAttempts => "Too many attempts. Wait a minute, then try again.",
            DataServiceError.Unreachable => "Can't reach the server. Check the connection and try again.",
            DataServiceError.StorageFailed => "This device cannot store your sign-in safely. Restart it and try again.",
            _ => "The server had a problem. Please try again.",
        };
    }

    /// <summary>Why the back end refused one row of an import. Its field messages are in the text, as a row has no marked fields.</summary>
    public static string ForRow(DataServiceException failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return failure.FieldErrors.Count > 0
            ? string.Join(" ", failure.FieldErrors.Select(error => ForField(error.Value, error.Key)))
            : For(failure);
    }

    /// <summary>
    /// An API field message with the label the user sees: "recipientPhone must have…" becomes "Phone must have…".
    /// </summary>
    public static string ForField(string message, string apiName)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(apiName);
        var label = Labels.GetValueOrDefault(apiName, apiName);
        return message.Replace($"The {apiName} field", label, StringComparison.OrdinalIgnoreCase)
            .Replace($"The field {apiName}", label, StringComparison.OrdinalIgnoreCase)
            .Replace(apiName, label, StringComparison.OrdinalIgnoreCase);
    }
}

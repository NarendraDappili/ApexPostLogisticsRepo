namespace ApexPost.Branch.Services;

/// <summary>Whether the app may use a part of the device, such as its camera.</summary>
public enum AccessState
{
    /// <summary>Not asked yet.</summary>
    Unknown,
    Granted,

    /// <summary>The user said no. The app may ask again.</summary>
    Denied,

    /// <summary>The user said no for good: Android no longer shows the question, so only its settings can change it.</summary>
    DeniedPermanently,

    /// <summary>This device cannot do it at all.</summary>
    NotAvailable,
}

/// <summary>Permissions, asked for at the moment they are needed. The ViewModels use this and not the platform.</summary>
public interface IDeviceAccess
{
    /// <summary>Whether the scanner can use a camera here. Not on Windows, where the barcode library does not support it.</summary>
    bool CanScan { get; }

    /// <summary>Asks the user, unless the permission is already given or refused for good.</summary>
    Task<AccessState> RequestAsync<TPermission>() where TPermission : Permissions.BasePermission, new();

    /// <summary>Opens the app's page in the device's settings. Ends when the user is back: true if the permission is now given.</summary>
    Task<bool> OpenSettingsAsync<TPermission>() where TPermission : Permissions.BasePermission, new();
}

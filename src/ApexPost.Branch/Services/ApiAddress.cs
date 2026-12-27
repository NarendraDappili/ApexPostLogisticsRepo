namespace ApexPost.Branch.Services;

/// <summary>
/// The address of the ApexPost API: the only place in the app that names it. The ports are those of the API's launch
/// profiles (src/ApexPost.Api/Properties/launchSettings.json).
/// </summary>
public static class ApiAddress
{
#if ANDROID
    /// <summary>
    /// The Android emulator reaches the PC it runs on as 10.0.2.2; its own "localhost" is the emulated phone. A phone on
    /// a USB cable reaches the PC as its own localhost, once "adb reverse tcp:5245 tcp:5245" has run. Neither trusts the
    /// PC's development certificate, so both use the API's http address. Development only: network_security_config.xml
    /// allows plain HTTP for these two addresses, and only in Debug builds.
    /// </summary>
    public static string Value { get; } =
        DeviceInfo.Current.DeviceType == DeviceType.Virtual ? "http://10.0.2.2:5245/" : "http://localhost:5245/";
#elif WINDOWS
    /// <summary>The Windows app runs on the same PC as the API and trusts its development certificate.</summary>
    public static string Value => "https://localhost:7245/";
#else
#error Set the API address for this platform.
#endif
}

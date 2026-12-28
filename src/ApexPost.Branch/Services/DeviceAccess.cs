#if ANDROID
using ZXing.Net.Maui;
#endif

namespace ApexPost.Branch.Services;

public sealed class DeviceAccess : IDeviceAccess
{
#if ANDROID
    public bool CanScan => BarcodeScanning.IsSupported;
#else
    public bool CanScan => false;
#endif

    public async Task<AccessState> RequestAsync<TPermission>() where TPermission : Permissions.BasePermission, new()
    {
        if (IsGiven(await Permissions.RequestAsync<TPermission>())) return AccessState.Granted;
        // After a refusal Android wants an app to explain itself before it asks again. When it does not, the user has
        // refused for good and it will not show the question any more.
        return Permissions.ShouldShowRationale<TPermission>() ? AccessState.Denied : AccessState.DeniedPermanently;
    }

    public async Task<bool> OpenSettingsAsync<TPermission>() where TPermission : Permissions.BasePermission, new()
    {
        var window = Application.Current!.Windows[0];
        var back = new TaskCompletionSource();
        void OnBack(object? sender, EventArgs e) => back.TrySetResult();

#if WINDOWS
        // A desktop window stays open behind the settings, so it is not resumed but activated. Windows has a page for each
        // permission, and the only one this app asks for there is the location.
        window.Activated += OnBack;
#else
        window.Resumed += OnBack;
#endif
        try
        {
#if WINDOWS
            await Launcher.Default.OpenAsync("ms-settings:privacy-location");
#else
            AppInfo.Current.ShowSettingsUI();
#endif
            await back.Task;
        }
        finally
        {
#if WINDOWS
            window.Activated -= OnBack;
#else
            window.Resumed -= OnBack;
#endif
        }

        return IsGiven(await Permissions.CheckStatusAsync<TPermission>());
    }

    // Restricted is a location that is only approximate, by the user's choice. It is enough, and its accuracy is shown.
    private static bool IsGiven(PermissionStatus status) => status is PermissionStatus.Granted or PermissionStatus.Restricted;
}

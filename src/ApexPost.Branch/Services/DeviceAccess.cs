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
        if (await Permissions.RequestAsync<TPermission>() == PermissionStatus.Granted) return AccessState.Granted;
        // After a refusal Android wants an app to explain itself before it asks again. When it does not, the user has
        // refused for good and it will not show the question any more.
        return Permissions.ShouldShowRationale<TPermission>() ? AccessState.Denied : AccessState.DeniedPermanently;
    }

    public async Task<bool> OpenSettingsAsync<TPermission>() where TPermission : Permissions.BasePermission, new()
    {
        var window = Application.Current!.Windows[0];
        var back = new TaskCompletionSource();
        void OnResumed(object? sender, EventArgs e) => back.TrySetResult();

        window.Resumed += OnResumed;
        try
        {
            AppInfo.Current.ShowSettingsUI();
            await back.Task;
        }
        finally
        {
            window.Resumed -= OnResumed;
        }

        return await Permissions.CheckStatusAsync<TPermission>() == PermissionStatus.Granted;
    }
}

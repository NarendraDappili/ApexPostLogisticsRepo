using ApexPost.Courier.Services;
using CommunityToolkit.Maui.Alerts;
using Microsoft.Windows.AppNotifications;

namespace ApexPost.Courier.Platforms.Windows.Services;

public sealed class WindowsToastService : IToastService
{
    public void Show(string message)
    {
        // A toast is a Windows notification here, and Windows has none for some apps, such as one that runs as
        // administrator. The toolkit would then throw and close the app, only because of a short message.
        if (!AppNotificationManager.IsSupported()) return;

        MainThread.BeginInvokeOnMainThread(async () => await Toast.Make(message).Show());
    }
}

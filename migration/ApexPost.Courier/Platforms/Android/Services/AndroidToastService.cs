using ApexPost.Courier.Services;
using CommunityToolkit.Maui.Alerts;

namespace ApexPost.Courier.Platforms.Android.Services;

public sealed class AndroidToastService : IToastService
{
    public void Show(string message) => MainThread.BeginInvokeOnMainThread(async () => await Toast.Make(message).Show());
}

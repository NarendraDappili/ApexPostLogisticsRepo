using Android.Widget;
using ApexPost.Courier.Droid.Services;
using ApexPost.Courier.Services;

[assembly: Xamarin.Forms.Dependency(typeof(ToastService))]

namespace ApexPost.Courier.Droid.Services
{
    public class ToastService : IToastService
    {
        public void Show(string message)
        {
            Toast.MakeText(Android.App.Application.Context, message, ToastLength.Short).Show();
        }
    }
}

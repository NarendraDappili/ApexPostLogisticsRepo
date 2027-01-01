using Android.OS;
using ApexPost.Courier.Droid.Services;
using ApexPost.Courier.Services;

[assembly: Xamarin.Forms.Dependency(typeof(DeviceInfoService))]

namespace ApexPost.Courier.Droid.Services
{
    public class DeviceInfoService : IDeviceInfoService
    {
        public string GetDeviceDescription()
        {
            return $"{Build.Manufacturer} {Build.Model} \u00b7 Android {Build.VERSION.Release}";
        }
    }
}

using ApexPost.Courier.Services;

namespace ApexPost.Courier.Platforms.Android.Services;

public sealed class AndroidDeviceInfoService(IDeviceInfo device) : IDeviceInfoService
{
    public string GetDeviceDescription() => $"{device.Manufacturer} {device.Model} · Android {device.VersionString}";
}

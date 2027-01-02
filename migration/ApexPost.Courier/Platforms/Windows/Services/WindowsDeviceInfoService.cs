using ApexPost.Courier.Services;

namespace ApexPost.Courier.Platforms.Windows.Services;

public sealed class WindowsDeviceInfoService(IDeviceInfo device) : IDeviceInfoService
{
    public string GetDeviceDescription() => $"{device.Manufacturer} {device.Model} · Windows {device.VersionString}";
}

namespace ApexPost.Courier.Services;

/// <summary>Describes the courier's device for the page header. Implemented for each platform.</summary>
public interface IDeviceInfoService
{
    string GetDeviceDescription();
}

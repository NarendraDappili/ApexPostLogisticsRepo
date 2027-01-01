namespace ApexPost.Courier.Services
{
    /// <summary>Describes the courier's device for the page header. Implemented in each platform project.</summary>
    public interface IDeviceInfoService
    {
        string GetDeviceDescription();
    }
}

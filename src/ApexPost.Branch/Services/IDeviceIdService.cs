namespace ApexPost.Branch.Services;

/// <summary>The id of this installation of the app. The API stores it with every change the device sends.</summary>
public interface IDeviceIdService
{
    /// <summary>The id: made on the first launch, and the same one from then on. Never throws.</summary>
    Task<Guid> GetAsync();
}

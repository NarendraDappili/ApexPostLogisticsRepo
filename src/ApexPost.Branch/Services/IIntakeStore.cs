using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>The parcels received at this counter. They are kept on this device, because the API has no endpoint for them.</summary>
public interface IIntakeStore
{
    /// <summary>The intakes of one shipment, the latest first.</summary>
    Task<IReadOnlyList<Intake>> GetAsync(string trackingNumber);

    Task AddAsync(Intake intake);
}

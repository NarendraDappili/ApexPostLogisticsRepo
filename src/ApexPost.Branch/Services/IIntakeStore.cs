using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>The parcels received at this counter. They are kept on this device, because the API has no endpoint for them.</summary>
public interface IIntakeStore
{
    /// <summary>The intakes of one shipment, the latest first.</summary>
    Task<IReadOnlyList<Intake>> GetAsync(string trackingNumber);

    /// <summary>The intakes of one day on this device's clock, in the order they came in.</summary>
    Task<IReadOnlyList<Intake>> GetAsync(DateOnly day);

    Task AddAsync(Intake intake);
}

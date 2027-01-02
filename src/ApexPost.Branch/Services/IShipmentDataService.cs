using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Everything the app asks of the back end. Only ViewModels use it. There are two implementations:
/// <see cref="InMemoryShipmentDataService"/> with sample data, and the one that calls the ApexPost API. Both return
/// the same models and fail in the same way, so replacing one with the other changes no page and no ViewModel.
/// <para>Every method throws <see cref="DataServiceException"/>, and nothing else, when the back end refuses the
/// request or cannot be reached.</para>
/// </summary>
public interface IShipmentDataService
{
    /// <summary>The signed-in user, or null.</summary>
    SignedInUser? User { get; }

    /// <summary>The back end no longer accepts the session (401). The session has already been cleared.</summary>
    event EventHandler? SessionExpired;

    /// <summary>
    /// Once, when the app starts: signs the user of the last run in again. Without a stored session, or with one that
    /// cannot be read, <see cref="User"/> stays null. A session that has run out is kept: only the back end ends it, so
    /// the app still opens without a network. Never throws.
    /// </summary>
    Task RestoreSessionAsync();

    Task<SignedInUser> SignInAsync(string userName, string password);

    void SignOut();

    Task<ShipmentTotals> GetTotalsAsync();

    Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query);

    Task<Shipment> GetShipmentAsync(string trackingNumber);

    Task<IReadOnlyList<Scan>> GetScansAsync(string trackingNumber);

    Task<Shipment> CreateShipmentAsync(string trackingNumber, ShipmentDetails details);

    Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDetails details);

    Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status);

    Task DeleteShipmentAsync(string trackingNumber);
}

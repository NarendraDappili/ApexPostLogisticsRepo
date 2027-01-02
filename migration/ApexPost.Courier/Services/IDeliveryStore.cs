using ApexPost.Courier.Models;

namespace ApexPost.Courier.Services;

public interface IDeliveryStore
{
    /// <summary>Loads today's deliveries from the JSON file embedded in the app.</summary>
    Task<IReadOnlyList<Delivery>> LoadTodayAsync();
}

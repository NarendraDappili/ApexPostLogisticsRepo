using System.Text.Json;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.Services;

public sealed class DeliveryStore : IDeliveryStore
{
    private const string ResourceName = "ApexPost.Courier.Data.deliveries.json";

    public async Task<IReadOnlyList<Delivery>> LoadTodayAsync()
    {
        // As in the legacy app: simulate a slow network, so that the loading indicator can be seen.
        await Task.Delay(800);

        await using var stream = typeof(DeliveryStore).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"{ResourceName} is not embedded in the app.");
        return await JsonSerializer.DeserializeAsync<List<Delivery>>(stream) ?? [];
    }
}

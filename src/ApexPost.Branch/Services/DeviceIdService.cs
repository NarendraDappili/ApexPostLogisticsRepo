using System.Diagnostics;

namespace ApexPost.Branch.Services;

/// <summary>
/// Keeps the device id in <see cref="ISecureStorage"/>. It is a random GUID, not a number of the phone, so it says nothing
/// about the device or its owner. If it is lost (the app was reinstalled, or the store was damaged), a new one is made.
/// </summary>
public sealed class DeviceIdService : IDeviceIdService
{
    private const string Key = "device-id";
    private readonly ISecureStorage _storage;

    // Read once, whoever asks first; two callers at the first launch must not make two ids.
    private readonly Lazy<Task<Guid>> _id;

    public DeviceIdService(ISecureStorage storage)
    {
        ArgumentNullException.ThrowIfNull(storage);
        _storage = storage;
        _id = new Lazy<Task<Guid>>(ReadOrCreateAsync);
    }

    public Task<Guid> GetAsync() => _id.Value;

    private async Task<Guid> ReadOrCreateAsync()
    {
        try
        {
            if (Guid.TryParse(await _storage.GetAsync(Key), out var stored)) return stored;
        }
        catch (Exception failure)
        {
            Debug.WriteLine($"The device id cannot be read: {failure.GetType().Name}");
        }

        var created = Guid.NewGuid();
        try
        {
            await _storage.SetOrResetAsync(Key, created.ToString());
        }
        catch (Exception failure)
        {
            // The app works with this id until it closes.
            Debug.WriteLine($"The device id cannot be stored: {failure.GetType().Name}");
        }

        return created;
    }
}

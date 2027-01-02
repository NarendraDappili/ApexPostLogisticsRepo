using System.Diagnostics;

namespace ApexPost.Branch.Services;

/// <summary>Getting over a secure storage that no longer works, for example because the device's keys have changed.</summary>
internal static class SecureStorageExtensions
{
    /// <summary>Stores a value. When that fails, empties the store, which can no longer be read anyway, and tries once more.</summary>
    public static async Task SetOrResetAsync(this ISecureStorage storage, string key, string value)
    {
        try
        {
            await storage.SetAsync(key, value);
        }
        catch (Exception failure)
        {
            Debug.WriteLine($"The secure storage is emptied: {failure.GetType().Name}");
            storage.TryRemoveAll();
            await storage.SetAsync(key, value);
        }
    }

    public static void TryRemoveAll(this ISecureStorage storage)
    {
        try
        {
            storage.RemoveAll();
        }
        catch (Exception failure)
        {
            Debug.WriteLine($"The secure storage cannot be emptied: {failure.GetType().Name}");
        }
    }
}

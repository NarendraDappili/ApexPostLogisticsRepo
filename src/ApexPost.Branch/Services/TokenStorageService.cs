using System.Diagnostics;
using System.Text.Json;

namespace ApexPost.Branch.Services;

/// <summary>
/// <see cref="ITokenStorageService"/> on <see cref="ISecureStorage"/>: encrypted with a key from the Android Keystore, and
/// on Windows with the user's own key. The session is one value, so a token is never stored without its user.
/// </summary>
public sealed class TokenStorageService(ISecureStorage storage) : ITokenStorageService
{
    private const string Key = "session";

    public async Task<StoredSession?> ReadAsync()
    {
        try
        {
            if (await storage.GetAsync(Key) is not { Length: > 0 } json) return null;
            if (JsonSerializer.Deserialize<StoredSession>(json) is { AccessToken.Length: > 0, UserName.Length: > 0 } session) return session;
        }
        catch (Exception failure)
        {
            // Any exception: each platform throws its own when its keys have changed or the file is damaged. Only the
            // type is written, because a message could quote what was read.
            Debug.WriteLine($"The stored session cannot be read: {failure.GetType().Name}");
        }

        Clear();
        return null;
    }

    public async Task SaveAsync(StoredSession session)
    {
        try
        {
            await storage.SetOrResetAsync(Key, JsonSerializer.Serialize(session));
        }
        catch (Exception failure)
        {
            throw new DataServiceException(DataServiceError.StorageFailed, innerException: failure);
        }
    }

    public void Clear()
    {
        try
        {
            storage.Remove(Key);
        }
        catch (Exception failure)
        {
            Debug.WriteLine($"The stored session cannot be removed: {failure.GetType().Name}");
            storage.TryRemoveAll();
        }
    }
}

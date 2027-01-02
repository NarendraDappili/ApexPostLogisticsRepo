namespace ApexPost.Branch.Services;

/// <summary>
/// The only place the access token is kept: the device's secure storage. Nothing here throws because of a broken store,
/// except <see cref="SaveAsync"/>, which has to say that it did not save.
/// </summary>
public interface ITokenStorageService
{
    /// <summary>The stored session, or null when there is none. One that cannot be read is removed and is also null.</summary>
    Task<StoredSession?> ReadAsync();

    /// <exception cref="DataServiceException">The device cannot store it (<see cref="DataServiceError.StorageFailed"/>).</exception>
    Task SaveAsync(StoredSession session);

    void Clear();
}

/// <summary>What is stored: the token, whose it is and when it ends. The API issues no refresh token.</summary>
public sealed record StoredSession(string AccessToken, string UserName, DateTimeOffset ExpiresAtUtc)
{
    // A record would otherwise print the token.
    public override string ToString() => UserName;
}

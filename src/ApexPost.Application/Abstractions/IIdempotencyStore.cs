using ApexPost.Application.Validation;

namespace ApexPost.Application.Abstractions;

/// <summary>A request that carries an Idempotency-Key.</summary>
/// <param name="Key">The ID the device gave the change; a repeat has the same one.</param>
/// <param name="DeviceId">The device that sent it, when it said so.</param>
/// <param name="Hash">SHA-256 of the method, path and body, to recognise a key that is used for something else.</param>
public sealed record IdempotentRequest(Guid Key, Guid? DeviceId, string Method, string Path, byte[] Hash);

/// <summary>A successful response, as it is kept for a repeat of its request.</summary>
public sealed record IdempotentResponse(int StatusCode, string? ContentType, string? Location, string Body);

/// <summary>The keys of the requests that were handled, each with its response.</summary>
public interface IIdempotencyStore
{
    /// <summary>
    /// Runs <paramref name="handle"/> if the key is new, and saves the key and the response in the same transaction as
    /// the changes that <paramref name="handle"/> made. When two requests with one key arrive together, the second
    /// waits for the first. A <paramref name="handle"/> that returns null (the request failed) or throws leaves
    /// nothing behind, neither its changes nor the key, so the same key can be sent again.
    /// </summary>
    /// <returns>The first response if the key was handled before; null if <paramref name="handle"/> ran now.</returns>
    /// <exception cref="RequestValidationException">The key was used for a different request.</exception>
    Task<IdempotentResponse?> RunOnceAsync(IdempotentRequest request, Func<Task<IdempotentResponse?>> handle, CancellationToken cancellationToken = default);
}

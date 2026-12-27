using System.Net.Http.Headers;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Adds the signed-in user's token to every request. Like the client's own <see cref="BearerTokenHandler"/>, it refuses
/// to send anything over plain HTTP to another machine, because the password and the token could be read on the way.
/// <para>That handler allows plain HTTP to the device itself only, and the Android emulator needs one address more: it
/// reaches the development PC as http://10.0.2.2. The exception is for that address alone and is compiled only into Debug builds for Android.</para>
/// </summary>
internal sealed class SessionTokenHandler(Func<string?> getToken) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsSafe(request.RequestUri))
        {
            throw new InvalidOperationException("The API address must use https://. See ApiAddress.");
        }

        if (getToken() is { } token) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return base.SendAsync(request, cancellationToken);
    }

    private static bool IsSafe(Uri? address) =>
#if ANDROID && DEBUG
        address?.Host == "10.0.2.2" ||
#endif
        BearerTokenHandler.IsSafeForSecrets(address);
}

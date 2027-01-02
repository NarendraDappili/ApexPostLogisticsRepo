using System.Net.Http.Headers;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Adds the token from the secure storage to every request, and keeps no copy of it. Without a token only the sign-in is
/// sent: any other request ends the session here, so a store that broke leads to the sign-in page, also without a network.
/// <para>Like the client's own <see cref="BearerTokenHandler"/>, it refuses to send anything over plain HTTP to another
/// machine, because the password and the token could be read on the way.</para>
/// <para>That handler allows plain HTTP to the device itself only, and the Android emulator needs one address more: it
/// reaches the development PC as http://10.0.2.2. The exception is for that address alone and is compiled only into Debug builds for Android.</para>
/// </summary>
internal sealed class AuthTokenHandler(ITokenStorageService tokens) : DelegatingHandler
{
    private const string SignInPath = "/auth/token";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsSafe(request.RequestUri))
        {
            throw new InvalidOperationException("The API address must use https://. See ApiAddress.");
        }

        if (request.RequestUri?.AbsolutePath.EndsWith(SignInPath, StringComparison.Ordinal) != true)
        {
            var session = await tokens.ReadAsync() ?? throw new DataServiceException(DataServiceError.SessionExpired);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private static bool IsSafe(Uri? address) =>
#if ANDROID && DEBUG
        address?.Host == "10.0.2.2" ||
#endif
        BearerTokenHandler.IsSafeForSecrets(address);
}

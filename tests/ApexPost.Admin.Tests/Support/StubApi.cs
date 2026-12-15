using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ApexPost.Admin.Tests.Support;

/// <summary>
/// The ApexPost API as the panel sees it, in memory: the panel's HttpClient sends to this handler in place of the
/// network (no socket is opened, as NoRealNetworkTests requires). It signs in one admin account, issues a token that
/// expires on the test's clock, lists shipments for that token only, and records what it was sent.
/// </summary>
internal sealed class StubApi(TimeProvider clock)
{
    public const string AdminPassword = "correct horse battery staple, test only";
    public const int ShipmentCount = 42;

    private readonly ConcurrentQueue<Recorded> _requests = new();
    private readonly ConcurrentBag<string> _issued = [];

    /// <summary>The roles the next token carries; the API gives admin accounts Admin only.</summary>
    public string[] Roles { get; set; } = ["Admin"];

    /// <summary>Answer every sign-in with 429, as the API's rate limit does.</summary>
    public bool RateLimited { get; set; }

    /// <summary>Fail every request as if the API were down.</summary>
    public bool Unreachable { get; set; }

    /// <summary>Refuse every token, as the API does once a token has expired.</summary>
    public bool RefuseTokens { get; set; }

    public IReadOnlyCollection<Recorded> Requests => _requests.ToArray();

    public IReadOnlyCollection<string> IssuedTokens => _issued.ToArray();

    public HttpMessageHandler CreateHandler() => new Handler(this);

    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        _requests.Enqueue(new Recorded(request.Method.Method, request.RequestUri, request.Headers.Authorization?.ToString()));
        if (Unreachable) throw new HttpRequestException("No connection could be made to the API (test).");

        if (request.Method == HttpMethod.Post && path == "/api/v2/auth/token")
        {
            if (RateLimited) return Problem(HttpStatusCode.TooManyRequests, "Too many sign-in attempts.");
            using var body = await JsonDocument.ParseAsync(await request.Content!.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var userName = body.RootElement.GetProperty("userName").GetString();
            var password = body.RootElement.GetProperty("password").GetString();
            if (!string.Equals(userName, TestTokens.AdminUserName, StringComparison.OrdinalIgnoreCase) || password != AdminPassword)
            {
                return Problem(HttpStatusCode.Unauthorized, "Sign-in failed.");
            }

            var token = TestTokens.Jwt(TestTokens.AdminUserName, Roles);
            _issued.Add(token);
            return Json(new { accessToken = token, tokenType = "Bearer", expiresAtUtc = clock.GetUtcNow().AddHours(1) });
        }

        if (request.Method == HttpMethod.Get && path == "/api/v2/shipments")
        {
            var bearer = request.Headers.Authorization;
            if (RefuseTokens || bearer?.Scheme != "Bearer" || !_issued.Contains(bearer.Parameter!)) return Problem(HttpStatusCode.Unauthorized, "Unauthorized");
            return Json(new { items = Array.Empty<object>(), page = 1, pageSize = 1, totalCount = ShipmentCount, totalPages = ShipmentCount });
        }

        return Problem(HttpStatusCode.NotFound, "Not found");
    }

    private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };

    private static HttpResponseMessage Problem(HttpStatusCode status, string title) =>
        new(status) { Content = JsonContent.Create(new { type = "about:blank", title, status = (int)status }, mediaType: new("application/problem+json")) };

    public sealed record Recorded(string Method, Uri Uri, string? Authorization);

    private sealed class Handler(StubApi api) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            api.AnswerAsync(request, cancellationToken);
    }
}

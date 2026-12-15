using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.Courier.IntegrationTests.Api;

/// <summary>
/// Stands in for the network under the app's HttpClient pipeline: the app's own handlers (AuthHeaderHandler) still
/// run, and every request that reaches the wire is recorded with its body. The answer comes from <see cref="Respond"/>.
/// </summary>
internal sealed class StubServer : HttpMessageHandler
{
    private readonly ConcurrentQueue<Recorded> _requests = new();

    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => Json(HttpStatusCode.OK, "{}");

    /// <summary>When set, answers instead of <see cref="Respond"/>, for example after a delay that a timeout cuts short.</summary>
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? RespondAsync { get; set; }

    /// <summary>Answers with these, in order, one per request; the last one repeats.</summary>
    public void RespondInTurn(params Func<HttpResponseMessage>[] answers)
    {
        var next = 0;
        Respond = _ => answers[Math.Min(Interlocked.Increment(ref next) - 1, answers.Length - 1)]();
    }

    public IReadOnlyList<Recorded> Requests => [.. _requests];

    /// <summary>Makes every HttpClient the app's factory creates send through this stub.</summary>
    public void Install(IServiceCollection services) => services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => this));

    public static HttpResponseMessage Json(HttpStatusCode status, string json, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, mediaType) };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        _requests.Enqueue(new Recorded(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), body, System.Diagnostics.Activity.Current?.Context));
        return RespondAsync is { } respondAsync ? await respondAsync(request, cancellationToken) : Respond(request);
    }

    // The factory disposes handlers it recycles; the stub outlives them for the test's assertions.
    protected override void Dispose(bool disposing)
    {
    }

    /// <param name="Span">
    /// The span current when the request reached the wire. A real socket handler writes it as the W3C traceparent
    /// header, so it is the trace the server joins (UploadTracingTests).
    /// </param>
    public sealed record Recorded(HttpMethod Method, Uri Uri, string? Authorization, string? Body, System.Diagnostics.ActivityContext? Span);
}

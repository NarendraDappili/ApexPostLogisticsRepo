using System.Security.Cryptography;
using System.Text;
using ApexPost.Application.Abstractions;
using ApexPost.Application.Validation;
using Microsoft.AspNetCore.Authorization;

namespace ApexPost.Api.Idempotency;

/// <summary>
/// Handles a POST or PATCH with an Idempotency-Key once (Week 10, OF5). A device that lost the response sends the same
/// request with the same key again, and gets the first response with <see cref="ReplayedHeader"/> instead of a second
/// row. The rules are in API-NOTES.md, "Idempotency-Key".
/// <list type="bullet">
/// <item>It runs after authorization, so a repeat needs a valid token and the role as well.</item>
/// <item>An anonymous endpoint is left alone: the sign-in answers with an access token, which must never be stored.</item>
/// <item>A request without the header works as before.</item>
/// </list>
/// </summary>
internal sealed class IdempotencyMiddleware(RequestDelegate next, ILogger<IdempotencyMiddleware> logger)
{
    public const string KeyHeader = "Idempotency-Key";
    public const string DeviceHeader = "X-Device-Id";
    public const string ReplayedHeader = "Idempotency-Replayed";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!Applies(context))
        {
            await next(context);
            return;
        }

        var request = new IdempotentRequest(
            ReadGuid(context.Request, KeyHeader),
            context.Request.Headers.ContainsKey(DeviceHeader) ? ReadGuid(context.Request, DeviceHeader) : null,
            context.Request.Method,
            context.Request.Path,
            await HashAsync(context.Request, context.RequestAborted));

        // The response is held back until its transaction has committed: the device must not hear 201 for a change that
        // is then lost.
        var body = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        IdempotentResponse? first;
        try
        {
            first = await context.RequestServices.GetRequiredService<IIdempotencyStore>().RunOnceAsync(request, () => HandleAsync(context, buffer), context.RequestAborted);
        }
        finally
        {
            context.Response.Body = body;
        }

        if (first is not null)
        {
            logger.LogInformation("Request {IdempotencyKey} was handled before; its first response was sent again", request.Key);
            await ReplayAsync(context.Response, first);
        }
        else if (buffer.Length > 0)
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(body, context.RequestAborted);
        }
    }

    private static bool Applies(HttpContext context) =>
        (HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPatch(context.Request.Method))
        && context.Request.Headers.ContainsKey(KeyHeader)
        && context.GetEndpoint() is { } endpoint
        && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;

    private static Guid ReadGuid(HttpRequest request, string header) =>
        Guid.TryParse(request.Headers[header], out var value) && value != Guid.Empty
            ? value
            : throw new RequestValidationException([$"{header}: {header} must be one GUID."]);

    // Method, path and body. The path is the rewritten one, so /api/intakes and /api/v2/intakes are the same request.
    private static async Task<byte[]> HashAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        request.EnableBuffering();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{request.Method} {request.Path}{request.QueryString}\n"));
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0) hash.AppendData(chunk, 0, read);
        request.Body.Position = 0;
        return hash.GetHashAndReset();
    }

    private async Task<IdempotentResponse?> HandleAsync(HttpContext context, MemoryStream buffer)
    {
        await next(context);
        var response = context.Response;
        await response.BodyWriter.FlushAsync(context.RequestAborted);
        return response.StatusCode is >= 200 and < 300
            ? new IdempotentResponse(response.StatusCode, response.ContentType, response.Headers.Location, Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length))
            : null;
    }

    private static async Task ReplayAsync(HttpResponse response, IdempotentResponse first)
    {
        response.StatusCode = first.StatusCode;
        response.ContentType = first.ContentType;
        if (first.Location is not null) response.Headers.Location = first.Location;
        response.Headers[ReplayedHeader] = "true";
        if (first.Body.Length > 0) await response.WriteAsync(first.Body);
    }
}

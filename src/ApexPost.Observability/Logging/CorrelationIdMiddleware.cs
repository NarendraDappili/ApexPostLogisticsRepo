using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Serilog.Context;

namespace ApexPost.Observability.Logging;

/// <summary>
/// Gives every request a correlation ID and puts it on every log event of that request (property CorrelationId) and
/// on the response (X-Correlation-Id). A caller's own X-Correlation-Id is kept when it is short and plain (letters,
/// digits, - and _), so a client can follow its request through the logs; otherwise the W3C trace ID is used, which is
/// the ID the trace view shows (OBSERVABILITY.md).
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemName = "ApexPost.CorrelationId";
    public const string PropertyName = "CorrelationId";
    public const string TagName = "apexpost.correlation_id";

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var candidate = context.Request.Headers[HeaderName].FirstOrDefault();
        var correlationId = IsValid(candidate) ? candidate! : Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
        context.Items[ItemName] = correlationId;
        // On the request's span too, so a caller's own ID finds the trace in the dashboard (OBSERVABILITY.md §7).
        context.Features.Get<IHttpActivityFeature>()?.Activity.SetTag(TagName, correlationId);
        context.Response.OnStarting(static state =>
        {
            var httpContext = (HttpContext)state;
            httpContext.Response.Headers[HeaderName] = (string)httpContext.Items[ItemName]!;
            return Task.CompletedTask;
        }, context);
        using (LogContext.PushProperty(PropertyName, correlationId))
        {
            await next(context).ConfigureAwait(false);
        }
    }

    public static string Get(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Items.TryGetValue(ItemName, out var value) ? value as string ?? context.TraceIdentifier : context.TraceIdentifier;
    }

    private static bool IsValid(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 64 && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}

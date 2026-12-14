using System.Diagnostics;
using ApexPost.Application.Abstractions;
using ApexPost.Observability.Logging;

namespace ApexPost.Api.Composition;

/// <summary>
/// The current request's correlation ID, the one every log event of the request carries (see
/// <see cref="CorrelationIdMiddleware"/>), so the DataChanges rows an API call writes can be found from its logs. It is
/// the W3C trace ID, which is also the ProblemDetails <c>traceId</c>, unless the caller sent its own X-Correlation-Id.
/// None outside a request.
/// </summary>
internal sealed class ApiCorrelationContext(IHttpContextAccessor httpContextAccessor) : ICorrelationContext
{
    public string? CorrelationId => httpContextAccessor.HttpContext is { } context
        ? context.Items.TryGetValue(CorrelationIdMiddleware.ItemName, out var value) && value is string correlationId
            ? correlationId
            : Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier
        : null;
}

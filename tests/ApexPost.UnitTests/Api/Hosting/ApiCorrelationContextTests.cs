using System.Diagnostics;
using ApexPost.Api.Composition;
using ApexPost.Observability.Logging;
using Microsoft.AspNetCore.Http;

namespace ApexPost.UnitTests.Api.Hosting;

public sealed class ApiCorrelationContextTests
{
    [Fact]
    public void Uses_the_w3c_trace_id_of_the_current_request()
    {
        using var activity = new Activity("api-request").SetIdFormat(ActivityIdFormat.W3C).Start();
        var context = new ApiCorrelationContext(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });

        Assert.Equal(activity.TraceId.ToString(), context.CorrelationId);
        Assert.True(context.CorrelationId!.Length <= 64, "The DataChanges.CorrelationId column holds 64 characters.");
    }

    // Found in the S5 log sample: with a caller's X-Correlation-Id, the audit row had the trace ID and the request's
    // log events had the caller's ID, so the two could not be matched.
    [Fact]
    public void Uses_the_correlation_id_the_request_is_logged_with()
    {
        using var activity = new Activity("api-request").SetIdFormat(ActivityIdFormat.W3C).Start();
        var httpContext = new DefaultHttpContext();
        httpContext.Items[CorrelationIdMiddleware.ItemName] = "corr-from-the-caller";
        var context = new ApiCorrelationContext(new HttpContextAccessor { HttpContext = httpContext });

        Assert.Equal("corr-from-the-caller", context.CorrelationId);
    }

    [Fact]
    public void Falls_back_to_the_request_trace_identifier_without_an_activity()
    {
        Activity.Current = null;
        var httpContext = new DefaultHttpContext { TraceIdentifier = "0HN-TEST:00000001" };
        var context = new ApiCorrelationContext(new HttpContextAccessor { HttpContext = httpContext });

        Assert.Equal("0HN-TEST:00000001", context.CorrelationId);
    }

    [Fact]
    public void Has_no_correlation_id_outside_a_request()
    {
        var context = new ApiCorrelationContext(new HttpContextAccessor());

        Assert.Null(context.CorrelationId);
    }
}

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using ApexPost.Api.IntegrationTests.Endpoints;
using ApexPost.Api.IntegrationTests.Hosting;
using ApexPost.Api.Security;
using ApexPost.Application.Tracking;
using ApexPost.Observability.Logging;
using ApexPost.TestSupport;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace ApexPost.Api.IntegrationTests.Security;

/// <summary>
/// A5 distributed tracing (OBSERVABILITY.md §7) on a real database. A caller's W3C traceparent is continued: request
/// span, then the UploadScans span, then the SQL, all in the caller's trace, with the same trace ID on the request's
/// log events. What would be exported is captured by an in-memory exporter registered after the app's masking
/// processor, so the tests see exactly what OTLP would send.
/// </summary>
[Collection(SqlApiCollection.Name)]
public sealed class TelemetryTests(SqlApiFactory factory)
{
    [Fact]
    public async Task A_callers_traceparent_is_continued_through_the_upload_span_to_the_sql()
    {
        var (host, spans, logs) = Host();
        await using var _ = host;
        using var client = host.CreateClient();
        var number = SqlApiFactory.NextTrackingNumber();
        Assert.Equal(HttpStatusCode.Created, (await client.CreateAsync(number)).StatusCode);
        var traceId = ActivityTraceId.CreateRandom();
        var callerSpanId = ActivitySpanId.CreateRandom();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v2/shipments/{number}/scans") { Content = AuthorizationTests.Upload(TestTokens.CourierId, TestTokens.CourierId) };
        request.Headers.Add("traceparent", $"00-{traceId}-{callerSpanId}-01");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var trace = await TraceAsync(spans, traceId);
        var server = Assert.Single(trace, span => span.Kind == ActivityKind.Server);
        Assert.Equal(callerSpanId, server.ParentSpanId);
        var upload = Assert.Single(trace, span => span.Source.Name == TrackingTelemetry.Name);
        Assert.Equal((TrackingTelemetry.UploadScansSpan, number, 2, 2), (upload.OperationName, (string?)upload.GetTagItem(TrackingTelemetry.TrackingNumberTag), (int?)upload.GetTagItem("apexpost.scans.received"), (int?)upload.GetTagItem("apexpost.scans.accepted")));
        Assert.True(IsUnder(upload, server, trace), "The UploadScans span is inside the request's span.");
        var sql = trace.Where(span => span.Kind == ActivityKind.Client && span.Source.Name.Contains("SqlClient", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(sql);
        Assert.Contains(sql, span => IsUnder(span, upload, trace));
        // The request's span says who called and under which correlation ID, by ID only.
        Assert.Equal((TestTokens.CourierId, traceId.ToString()), ((string?)server.GetTagItem("apexpost.courier_id"), (string?)server.GetTagItem(CorrelationIdMiddleware.TagName)));
        Assert.Null(server.GetTagItem("client.address"));
        // The same trace ID is the correlation ID the caller gets back and the trace ID of every log event of the request.
        Assert.Equal(traceId.ToString(), Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName)));
        var requestLogs = logs.Events.Where(logged => logged.Properties.TryGetValue("RequestPath", out var path) && path.ToString().Contains("/scans", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(requestLogs);
        Assert.All(requestLogs, logged => Assert.Equal(traceId, logged.TraceId));
    }

    [Fact]
    public async Task Nothing_exported_holds_a_token_an_api_key_or_a_recipient_detail()
    {
        var (host, spans, _) = Host();
        await using var _ = host;
        string bearer;
        var number = SqlApiFactory.NextTrackingNumber();
        using (var staff = host.CreateClient())
        {
            bearer = staff.DefaultRequestHeaders.Authorization!.Parameter!;
            Assert.Equal(HttpStatusCode.Created, (await staff.CreateAsync(number)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/v2/shipments/{number}/scans", AuthorizationTests.Upload(TestTokens.CourierId))).StatusCode);
        }

        using (var partner = host.CreateClient())
        {
            partner.DefaultRequestHeaders.Authorization = null;
            partner.DefaultRequestHeaders.Add(PartnerApiKeyFilter.HeaderName, TestPartnerKeys.NorthwindKey);
            Assert.Equal(HttpStatusCode.OK, (await partner.GetAsync($"/api/v2/partner/shipments/{number}")).StatusCode);
        }

        // Three requests and their SQL were exported: the check below is not passing on nothing.
        await spans.WaitForAsync(exported => exported.Count(span => span.Kind == ActivityKind.Server) >= 3);
        var exported = spans.Snapshot();
        Assert.Contains(exported, span => span.GetTagItem("db.query.text") is string text && text.Contains("INSERT", StringComparison.Ordinal));
        string[] secrets = [bearer, bearer[..20], TestPartnerKeys.NorthwindKey, "Ama Mensah", "12 Harbour Road", "+44 20 7946 0000", "Depot 4"];
        Assert.All(exported, span => Assert.All(secrets, secret => Assert.DoesNotContain(secret, ExportedSpans.Exported(span), StringComparison.Ordinal)));
        Assert.DoesNotContain(exported, span => RecipientPhoneTrace.IsIn(ExportedSpans.Exported(span)));
    }

    [Fact]
    public async Task Each_upload_records_its_batch_size_on_the_scans_uploaded_histogram()
    {
        var (host, _, _) = Host();
        await using var _ = host;
        using var client = host.CreateClient();
        var meters = host.Services.GetRequiredService<IMeterFactory>();
        var batches = new List<int>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Name == TrackingTelemetry.ScansUploadedMetric && ReferenceEquals(instrument.Meter.Scope, meters)) meterListener.EnableMeasurementEvents(instrument);
            },
        };
        listener.SetMeasurementEventCallback<int>((_, value, _, _) =>
        {
            lock (batches) batches.Add(value);
        });
        listener.Start();
        var number = SqlApiFactory.NextTrackingNumber();
        Assert.Equal(HttpStatusCode.Created, (await client.CreateAsync(number)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v2/shipments/{number}/scans", AuthorizationTests.Upload(TestTokens.CourierId, TestTokens.CourierId, TestTokens.CourierId))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/shipments/{number}/scans", AuthorizationTests.Upload(TestTokens.CourierId))).StatusCode);

        lock (batches) Assert.Equal([3, 1], batches);
    }

    private (WebApplicationFactory<Program> Host, ExportedSpans Spans, CapturingLoggerProvider Logs) Host()
    {
        var spans = new ExportedSpans();
        var logs = new CapturingLoggerProvider();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            logs.AddTo(services);
            // After the app's own configuration, so after its masking processor: these are the spans OTLP would get.
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans));
        }));
        return (host, spans, logs);
    }

    // The request's span ends just after the response is written, so the trace is complete a moment later.
    private static async Task<List<Activity>> TraceAsync(ExportedSpans spans, ActivityTraceId traceId)
    {
        await spans.WaitForAsync(exported => exported.Any(span => span.TraceId == traceId && span.Kind == ActivityKind.Server));
        return [.. spans.Snapshot().Where(span => span.TraceId == traceId)];
    }

    private static bool IsUnder(Activity span, Activity ancestor, IReadOnlyList<Activity> trace)
    {
        for (var current = span; current is not null; current = trace.FirstOrDefault(candidate => candidate.SpanId == current.ParentSpanId))
        {
            if (current.ParentSpanId == ancestor.SpanId) return true;
        }

        return false;
    }
}

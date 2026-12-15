using System.Diagnostics;
using ApexPost.Courier.Api;
using ApexPost.Courier.Offline.Domain;
using ApexPost.Courier.Offline.Sync;
using ApexPost.Courier.Sync;
using ApexPost.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry.Trace;

namespace ApexPost.Courier.IntegrationTests.Sync;

/// <summary>
/// A5 distributed tracing, courier side (OBSERVABILITY.md §7). The app's upload spans start the trace, and each API
/// request leaves inside its shipment's batch span. .NET's socket handler writes that span as the W3C traceparent
/// header, so the API's spans join the courier's trace. No test opens a real connection (NoRealNetworkTests), so
/// this test checks the span the request goes out under, with the in-memory API. The API tests prove the other half:
/// a traceparent that arrives is continued. The live run in OBSERVABILITY.md §7.6 shows both over a real socket.
/// </summary>
public sealed class UploadTracingTests : IDisposable
{
    // Used by no other test: the tracer provider sees every courier span in the process, so the test picks its own.
    private const string TrackingNumber = "APX-37770001";

    private readonly CourierAppRun _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Each_upload_request_goes_out_inside_the_couriers_batch_span()
    {
        var spans = new ExportedSpans();
        using var host = _app.CreateHost(TextReader.Null, TextWriter.Null, configureServices: services =>
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans)));
        host.Services.GetRequiredService<CourierSession>().SignIn("CR-001");
        await host.Services.GetRequiredService<ITokenStore>().SaveAsync("fake-token-CR-001");

        var outcome = Assert.Single(await host.Services.GetRequiredService<IShipmentUploader>().UploadAsync([
            ShipmentScan.Record(TrackingNumber, ScanType.Pickup, "CR-001", "Riverside Depot", FixedTimes.Now.AddMinutes(-10))]));

        Assert.Equal(ScanUploadStatus.Accepted, outcome.Status);
        await spans.WaitForAsync(exported => exported.Any(IsThisBatch));
        var batch = spans.Snapshot().Single(IsThisBatch);
        var upload = spans.Snapshot().Single(span => span.OperationName == CourierTelemetry.UploadSpan && span.SpanId == batch.ParentSpanId);
        Assert.Equal((upload.TraceId, 1, 1), (batch.TraceId, (int?)batch.GetTagItem("apexpost.scans.sent"), (int?)upload.GetTagItem("apexpost.scans.pending")));
        // The request reached the wire in the batch span's trace, under that span: what traceparent carries.
        var sent = Assert.Single(_app.Api.Server.Requests, request => request.Uri.AbsolutePath.EndsWith($"/{TrackingNumber}/scans", StringComparison.Ordinal));
        Assert.NotNull(sent.Span);
        Assert.Equal((batch.TraceId, batch.SpanId), (sent.Span.Value.TraceId, sent.Span.Value.SpanId));
        Assert.True(sent.Span.Value.TraceFlags.HasFlag(ActivityTraceFlags.Recorded), "The trace is sampled, so the API records its spans too.");
        // The courier's token goes in the Authorization header, never into what is exported.
        Assert.All(spans.Snapshot().Where(span => span.TraceId == batch.TraceId),
            span => Assert.DoesNotContain("fake-token-CR-001", ExportedSpans.Exported(span), StringComparison.Ordinal));
    }

    [Fact]
    public void An_otlp_endpoint_that_is_not_an_http_url_stops_the_start_with_its_reason()
    {
        var exception = Assert.Throws<OptionsValidationException>(() => _app.CreateHost(TextReader.Null, TextWriter.Null, ["--Telemetry:OtlpEndpoint=localhost:4317"]));

        Assert.Contains("Telemetry:OtlpEndpoint", exception.Message, StringComparison.Ordinal);
    }

    // MOBILE-SECURITY.md, SF-23: the spans name tracking numbers, so they leave the device in clear text only to this
    // machine. Before the fix, a plain http:// address on another host was accepted.
    [Theory]
    [InlineData("http://collector.example:4317")]
    [InlineData("http://192.0.2.10:4318")]
    public void An_otlp_endpoint_over_plain_http_to_another_machine_stops_the_start_with_its_reason(string endpoint)
    {
        var exception = Assert.Throws<OptionsValidationException>(() => _app.CreateHost(TextReader.Null, TextWriter.Null, [$"--Telemetry:OtlpEndpoint={endpoint}"]));

        Assert.Contains("Telemetry:OtlpEndpoint must use https://", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://localhost:4317")]
    [InlineData("http://127.0.0.1:4318")]
    [InlineData("https://collector.example:4317")]
    public void An_otlp_endpoint_over_https_or_on_this_machine_is_accepted(string endpoint)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [CourierAppHost.OtlpEndpointSetting] = endpoint }).Build();

        Assert.Equal(new Uri(endpoint), CourierAppHost.OtlpEndpoint(configuration));
    }

    private static bool IsThisBatch(Activity span) =>
        span.OperationName == CourierTelemetry.BatchSpan && (string?)span.GetTagItem("apexpost.tracking_number") == TrackingNumber;
}

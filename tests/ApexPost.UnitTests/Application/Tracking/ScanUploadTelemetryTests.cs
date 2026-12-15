using System.Diagnostics;
using System.Diagnostics.Metrics;
using ApexPost.Application.Tracking;
using ApexPost.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace ApexPost.UnitTests.Application.Tracking;

/// <summary>
/// OBSERVABILITY.md §7: the scan upload's own span (ActivitySource ApexPost.Tracking) and metrics
/// (apexpost.scans.uploaded, apexpost.scans.processed). Other tests upload in parallel through the same static source,
/// so the spans are told apart by a parent activity started here, and the measurements by this test's meter factory.
/// </summary>
public sealed class ScanUploadTelemetryTests : IDisposable
{
    private static readonly DateTimeOffset Received = new(2026, 11, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Scanned = Received.AddHours(-3);

    private readonly InMemoryTrackingStore _store = new();
    private readonly SpyUnitOfWork _unitOfWork = new();
    private readonly ServiceProvider _services = new ServiceCollection().AddMetrics().BuildServiceProvider();
    private readonly List<Activity> _spans = [];
    private readonly ActivityListener _listener;
    private readonly Activity _caller = new("test-caller");

    public ScanUploadTelemetryTests()
    {
        _store.Seed(TrackedShipmentFactory.Create("APX-24000001"));
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == TrackingTelemetry.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_spans) _spans.Add(activity);
            },
        };
        ActivitySource.AddActivityListener(_listener);
        _caller.SetIdFormat(ActivityIdFormat.W3C).Start();
    }

    public void Dispose()
    {
        _caller.Stop();
        _listener.Dispose();
        _services.Dispose();
    }

    [Fact]
    public async Task An_upload_is_one_span_under_its_caller_with_the_counts_and_no_scan_text()
    {
        var pickup = Scan(TrackingScanType.Pickup, Scanned, note: "Left with the neighbour at 12 Harbour Road");
        var delivered = Scan(TrackingScanType.Delivered, Scanned.AddHours(1));

        await Service().UploadScansAsync("APX-24000001", [pickup, delivered]);

        var span = Assert.Single(Mine());
        Assert.Equal((TrackingTelemetry.UploadScansSpan, _caller.SpanId), (span.OperationName, span.ParentSpanId));
        Assert.Equal(
            ("APX-24000001", 2, 1, 0, 1, "PickedUp"),
            ((string?)span.GetTagItem(TrackingTelemetry.TrackingNumberTag), (int?)span.GetTagItem("apexpost.scans.received"), (int?)span.GetTagItem("apexpost.scans.accepted"),
             (int?)span.GetTagItem("apexpost.scans.duplicates"), (int?)span.GetTagItem("apexpost.scans.rejected"), (string?)span.GetTagItem("apexpost.shipment.status")));
        var saved = Assert.Single(span.Events);
        Assert.Equal((TrackingTelemetry.ScansSavedEvent, (object?)1), (saved.Name, saved.Tags.Single().Value));
        // A scan's location and note can be the recipient's address: neither is ever put on the span.
        Assert.DoesNotContain(span.TagObjects, tag => tag.Value is string text && (text.Contains("Depot", StringComparison.Ordinal) || text.Contains("Harbour", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Each_upload_records_its_batch_size_and_what_happened_to_each_scan()
    {
        var measurements = new List<(string Instrument, int Value, string? Outcome)>();
        using var meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == TrackingTelemetry.Name && ReferenceEquals(instrument.Meter.Scope, _services.GetRequiredService<IMeterFactory>())) listener.EnableMeasurementEvents(instrument);
            },
        };
        meterListener.SetMeasurementEventCallback<int>((instrument, value, tags, _) =>
            measurements.Add((instrument.Name, value, tags.ToArray().Select(tag => tag.Value as string).SingleOrDefault())));
        meterListener.Start();
        UploadedScan[] scans = [Scan(TrackingScanType.Pickup, Scanned), Scan(TrackingScanType.InTransit, Scanned.AddMinutes(40)), Scan(TrackingScanType.Delivered, Scanned.AddHours(1))];

        await Service().UploadScansAsync("APX-24000001", scans);
        await Service().UploadScansAsync("APX-24000001", scans[..2]);

        Assert.Equal([3, 2], measurements.Where(measurement => measurement.Instrument == TrackingTelemetry.ScansUploadedMetric).Select(measurement => measurement.Value));
        var processed = measurements.Where(measurement => measurement.Instrument == TrackingTelemetry.ScansProcessedMetric)
            .GroupBy(measurement => measurement.Outcome!).ToDictionary(group => group.Key, group => group.Sum(measurement => measurement.Value));
        Assert.Equal(("accepted", 2), ("accepted", processed["accepted"]));
        Assert.Equal(("duplicate", 2), ("duplicate", processed["duplicate"]));
        Assert.Equal(("rejected", 1), ("rejected", processed["rejected"]));
    }

    [Fact]
    public async Task An_upload_for_an_unknown_shipment_is_traced_but_not_counted()
    {
        var measured = false;
        using var meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (ReferenceEquals(instrument.Meter.Scope, _services.GetRequiredService<IMeterFactory>())) listener.EnableMeasurementEvents(instrument);
            },
        };
        meterListener.SetMeasurementEventCallback<int>((_, _, _, _) => measured = true);
        meterListener.Start();

        await Assert.ThrowsAsync<TrackedShipmentNotFoundException>(() => Service().UploadScansAsync("APX-99999999", [Scan(TrackingScanType.Pickup, Scanned)]));

        Assert.Equal(1, (int?)Assert.Single(Mine()).GetTagItem("apexpost.scans.received"));
        Assert.False(measured);
    }

    private List<Activity> Mine()
    {
        lock (_spans) return [.. _spans.Where(span => span.TraceId == _caller.TraceId)];
    }

    private ShipmentTrackingService Service() =>
        new(_store, _store, _unitOfWork, new FakeTimeProvider(Received), new TrackingTelemetry(_services.GetRequiredService<IMeterFactory>()));

    private static UploadedScan Scan(TrackingScanType type, DateTimeOffset scannedAt, string? note = null) =>
        new("scan::" + Guid.CreateVersion7(), type, "Depot 4", "CR-001", scannedAt, note);
}

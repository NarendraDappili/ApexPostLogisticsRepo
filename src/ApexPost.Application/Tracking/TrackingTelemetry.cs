using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ApexPost.Application.Tracking;

/// <summary>
/// The tracking use cases' own telemetry (OBSERVABILITY.md §7), named <see cref="Name"/> for both the span source and
/// the meter. The span <see cref="UploadScansSpan"/> wraps each scan upload, so the trace shows the business step
/// between the HTTP request and its SQL. The metrics count what the uploads carried.
/// <para>
/// Only counts, statuses and the tracking number are recorded. A scan's location and note are never recorded: a
/// delivery scan's location is the recipient's address.
/// </para>
/// </summary>
public sealed class TrackingTelemetry
{
    public const string Name = "ApexPost.Tracking";
    public const string UploadScansSpan = "UploadScans";
    public const string ScansSavedEvent = "apexpost.scans.saved";

    /// <summary>Histogram: the number of scans in each upload batch.</summary>
    public const string ScansUploadedMetric = "apexpost.scans.uploaded";

    /// <summary>Counter: scans processed, by <c>apexpost.scan.outcome</c> (accepted, duplicate, rejected).</summary>
    public const string ScansProcessedMetric = "apexpost.scans.processed";

    public const string TrackingNumberTag = "apexpost.tracking_number";
    public const string OutcomeTag = "apexpost.scan.outcome";

    /// <summary>The span source. Static, as .NET intends: a listener subscribes to it by name.</summary>
    public static readonly ActivitySource Source = new(Name);

    private readonly Histogram<int> _uploaded;
    private readonly Counter<int> _processed;

    /// <param name="meters">The host's meter factory, so a test host's measurements stay apart from another's.</param>
    public TrackingTelemetry(IMeterFactory meters)
    {
        ArgumentNullException.ThrowIfNull(meters);
        var meter = meters.Create(Name);
        _uploaded = meter.CreateHistogram(
            ScansUploadedMetric,
            unit: "{scan}",
            description: "Scans received per upload batch.",
            tags: null,
            advice: new InstrumentAdvice<int> { HistogramBucketBoundaries = [1, 2, 5, 10, 20, 50, 100] });
        _processed = meter.CreateCounter<int>(ScansProcessedMetric, unit: "{scan}", description: "Scans processed, by outcome.");
    }

    internal void RecordUpload(int received, ScanUploadResult result)
    {
        _uploaded.Record(received);
        _processed.Add(result.Accepted, new KeyValuePair<string, object?>(OutcomeTag, "accepted"));
        _processed.Add(result.DuplicatesSkipped, new KeyValuePair<string, object?>(OutcomeTag, "duplicate"));
        _processed.Add(result.Rejected.Count, new KeyValuePair<string, object?>(OutcomeTag, "rejected"));
    }
}

using System.Diagnostics;

namespace ApexPost.Courier.Sync;

/// <summary>
/// The courier app's spans (OBSERVABILITY.md §7). Each upload is a span, and each shipment's batch a child span whose
/// HTTP call carries the W3C traceparent header, so the API's request, its UploadScans span and its SQL join the same
/// trace. Only counts and tracking numbers are recorded, never a scan's location or note, and never the token.
/// <para>
/// The app head decides whether anything listens and where the spans go (ApexPost.Courier exports them over OTLP when
/// Telemetry:OtlpEndpoint is set).
/// </para>
/// </summary>
public static class CourierTelemetry
{
    public const string Name = "ApexPost.Courier";
    public const string UploadSpan = "UploadPendingScans";
    public const string BatchSpan = "UploadShipmentScans";

    public static readonly ActivitySource Source = new(Name);
}

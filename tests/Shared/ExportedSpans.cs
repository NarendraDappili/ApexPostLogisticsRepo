using System.Collections;
using System.Diagnostics;

namespace ApexPost.TestSupport;

/// <summary>
/// The spans a test host would send over OTLP, captured with OpenTelemetry's in-memory exporter
/// (<c>AddInMemoryExporter(spans)</c>, registered after the app's masking processor). The exporter adds from the
/// thread that ends each span while the test reads, so every access takes the same lock. Linked into each test project
/// that checks traces.
/// </summary>
internal sealed class ExportedSpans : ICollection<Activity>
{
    private readonly List<Activity> _spans = [];

    public int Count
    {
        get
        {
            lock (_spans) return _spans.Count;
        }
    }

    public bool IsReadOnly => false;

    /// <summary>A copy of the spans exported so far.</summary>
    public List<Activity> Snapshot()
    {
        lock (_spans) return [.. _spans];
    }

    /// <summary>Polls for up to five seconds: a request's span ends just after its response is written.</summary>
    public async Task WaitForAsync(Func<IReadOnlyList<Activity>, bool> condition)
    {
        for (var attempt = 0; attempt < 100 && !condition(Snapshot()); attempt++) await Task.Delay(50);
        if (!condition(Snapshot())) throw new TimeoutException("The expected spans were not exported within 5 seconds.");
    }

    /// <summary>Everything an exporter sends for a span: its name, tags, status and events with their tags.</summary>
    public static string Exported(Activity span) => string.Join(" ", [
        span.DisplayName,
        span.StatusDescription ?? "",
        .. span.TagObjects.Select(tag => $"{tag.Key}={tag.Value}"),
        .. span.Events.SelectMany(spanEvent => spanEvent.Tags.Select(tag => $"{spanEvent.Name}.{tag.Key}={tag.Value}")),
    ]);

    public void Add(Activity item)
    {
        lock (_spans) _spans.Add(item);
    }

    public void Clear()
    {
        lock (_spans) _spans.Clear();
    }

    public bool Contains(Activity item)
    {
        lock (_spans) return _spans.Contains(item);
    }

    public void CopyTo(Activity[] array, int arrayIndex)
    {
        lock (_spans) _spans.CopyTo(array, arrayIndex);
    }

    public bool Remove(Activity item)
    {
        lock (_spans) return _spans.Remove(item);
    }

    public IEnumerator<Activity> GetEnumerator() => Snapshot().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

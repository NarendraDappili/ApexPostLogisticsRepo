using System.Diagnostics;
using ApexPost.Observability.Logging;
using OpenTelemetry;

namespace ApexPost.Observability.Telemetry;

/// <summary>
/// What <see cref="SensitiveDataMaskingEnricher"/> does for log events, done for spans (OBSERVABILITY.md §5 and §7).
/// It runs when a span ends, before any exporter, and:
/// <list type="bullet">
/// <item>masks a tag whose name is sensitive, whatever its value;</item>
/// <item>masks tokens, emails and the values SQL Server quotes, inside any text tag and the status description (a failed
/// SQL command's span carries the server's message);</item>
/// <item>drops <c>client.address</c>: the caller's IP address is personal data, kept only on security events (SF-14).</item>
/// </list>
/// Exceptions are added to spans already masked, by <see cref="AddMaskedException"/>.
/// </summary>
public sealed class SensitiveDataActivityProcessor : BaseProcessor<Activity>
{
    /// <summary>Tags never exported.</summary>
    public static readonly IReadOnlySet<string> DroppedTags = new HashSet<string>(StringComparer.Ordinal) { "client.address" };

    public override void OnEnd(Activity data)
    {
        ArgumentNullException.ThrowIfNull(data);
        foreach (var (name, value) in data.TagObjects.ToList())
        {
            if (DroppedTags.Contains(name)) data.SetTag(name, null);
            else if (SensitiveData.IsSensitiveName(name)) data.SetTag(name, SensitiveData.Mask);
            else if (value is string text && !ReferenceEquals(SensitiveData.MaskText(text), text)) data.SetTag(name, SensitiveData.MaskText(text));
        }

        if (data.StatusDescription is { } description && !ReferenceEquals(SensitiveData.MaskText(description), description))
        {
            data.SetStatus(data.Status, SensitiveData.MaskText(description));
        }
    }

    /// <summary>
    /// Records <paramref name="exception"/> on the span as OpenTelemetry's "exception" event, with its message and stack
    /// trace masked and its real type kept.
    /// </summary>
    public static void AddMaskedException(Activity activity, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(exception);
        activity.AddException(exception, new TagList
        {
            { "exception.type", exception.GetType().FullName },
            { "exception.message", SensitiveData.MaskText(exception.Message) },
            { "exception.stacktrace", SensitiveData.MaskText(exception.ToString()) },
        });
    }
}

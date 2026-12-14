using System.Collections.Concurrent;
using System.Globalization;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace ApexPost.Admin.Tests.Support;

/// <summary>
/// A Serilog sink of the test host (ApexPostLogging reads sinks from the services): every event after masking, as the
/// console and the file get it.
/// </summary>
internal sealed class TestLogSink : ILogEventSink
{
    private static readonly CompactJsonFormatter Json = new();
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public IReadOnlyCollection<LogEvent> Events => _events.ToArray();

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    /// <summary>An event as the file sink writes it: message, every property and the exception.</summary>
    public static string Written(LogEvent logEvent)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        Json.Format(logEvent, writer);
        return writer.ToString();
    }
}

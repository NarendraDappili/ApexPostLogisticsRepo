using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability.Logging;

/// <summary>
/// The one sink of every ApexPost logger, in front of the real ones (console, file, a test's capture). An enricher can
/// mask properties but not the exception, whose text a sink writes as it is, and exception messages quote data: SQL
/// Server's "The duplicate key value is (ama@example.test)", for one. When the exception's text holds something
/// <see cref="SensitiveData.MaskText"/> would replace, the event is passed on with a <see cref="MaskedException"/>
/// in its place; otherwise the event is passed on untouched.
/// </summary>
public sealed class SensitiveExceptionSink(ILogEventSink sinks) : ILogEventSink, IDisposable
{
    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        if (logEvent.Exception is not { } exception || exception is MaskedException)
        {
            sinks.Emit(logEvent);
            return;
        }

        var text = exception.ToString();
        var masked = SensitiveData.MaskText(text);
        if (ReferenceEquals(masked, text))
        {
            sinks.Emit(logEvent);
            return;
        }

        sinks.Emit(new LogEvent(
            logEvent.Timestamp,
            logEvent.Level,
            new MaskedException(exception, masked),
            logEvent.MessageTemplate,
            logEvent.Properties.Select(property => new LogEventProperty(property.Key, property.Value)),
            logEvent.TraceId ?? default,
            logEvent.SpanId ?? default));
    }

    /// <summary>Disposed with the host's logger: flushes and closes the real sinks (the rolling file).</summary>
    public void Dispose() => (sinks as IDisposable)?.Dispose();
}

/// <summary>
/// Stands in for an exception whose text held sensitive data: <see cref="ToString"/> is the original's full text
/// (type, message, inner exceptions, stack trace) after masking, which is what the sinks write.
/// </summary>
public sealed class MaskedException : Exception
{
    private readonly string _text = string.Empty;

    public MaskedException()
    {
    }

    public MaskedException(string message)
        : base(message)
    {
    }

    public MaskedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal MaskedException(Exception original, string maskedText)
        : base(SensitiveData.MaskText(original.Message))
    {
        OriginalType = original.GetType().FullName;
        HResult = original.HResult;
        _text = maskedText;
    }

    /// <summary>The full name of the exception that was masked.</summary>
    public string? OriginalType { get; }

    public override string ToString() => _text.Length > 0 ? _text : base.ToString();
}

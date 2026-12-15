using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Display;

namespace ApexPost.Api.IntegrationTests.Hosting;

/// <summary>
/// Keeps every log entry written, so a test can check what was logged and at which level. The API host logs through
/// Serilog, so a host test registers this as a Serilog sink (<see cref="AddTo"/>) and sees each event after masking,
/// exactly as the real sinks do. A class tested on its own can still get it as a Microsoft logging provider.
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider, ILogEventSink
{
    // The message as Microsoft's formatter writes it: text and enum values without the quotes Serilog adds.
    private static readonly MessageTemplateTextFormatter LiteralMessage = new("{Message:l}", CultureInfo.InvariantCulture);
    private readonly ConcurrentQueue<LogEntry> _entries = new();
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public IReadOnlyList<LogEntry> Entries => [.. _entries];

    /// <summary>The Serilog events as the sinks receive them, with every property.</summary>
    public IReadOnlyList<LogEvent> Events => [.. _events];

    /// <summary>Makes this a sink of the host's Serilog logger (ApexPostLogging reads sinks from the services).</summary>
    public void AddTo(IServiceCollection services) => services.AddSingleton<ILogEventSink>(this);

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _entries);

    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        _events.Enqueue(logEvent);
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        LiteralMessage.Format(logEvent, writer);
        var category = logEvent.Properties.TryGetValue("SourceContext", out var source) && source is ScalarValue { Value: string name } ? name : string.Empty;
        _entries.Enqueue(new LogEntry(category, Level(logEvent.Level), writer.ToString(), logEvent.Exception));
    }

    public void Dispose()
    {
    }

    private static LogLevel Level(LogEventLevel level) => level switch
    {
        LogEventLevel.Verbose => LogLevel.Trace,
        LogEventLevel.Debug => LogLevel.Debug,
        LogEventLevel.Information => LogLevel.Information,
        LogEventLevel.Warning => LogLevel.Warning,
        LogEventLevel.Error => LogLevel.Error,
        _ => LogLevel.Critical,
    };

    public sealed record LogEntry(string Category, LogLevel Level, string Message, Exception? Exception);

    private sealed class Logger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            entries.Enqueue(new LogEntry(category, logLevel, formatter(state, exception), exception));
    }
}

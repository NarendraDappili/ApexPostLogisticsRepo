using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry;
using ApexPost.Observability.Telemetry;

namespace ApexPost.Observability.Logging;

/// <summary>
/// Serilog for the API and the Web app (OBSERVABILITY.md). Configuration decides the levels and the sinks (section
/// Serilog in appsettings.json); this code adds what must not be left to configuration: the enrichers and the masking.
/// </summary>
public static class ApexPostLogging
{
    public const string ApplicationProperty = "Application";
    public const string EnvironmentProperty = "EnvironmentName";

    /// <summary>
    /// Replaces the default logging providers with Serilog: every <c>ILogger</c> in the app writes through it.
    /// <para>
    /// Two loggers, because an exception cannot be masked in place (<see cref="SensitiveExceptionSink"/>). The front
    /// one takes Serilog:MinimumLevel from configuration, enriches and masks, and has a single sink that masks the
    /// exception. Behind it, the sinks logger has the rest of the Serilog section (console, file) and any
    /// <c>ILogEventSink</c> in the services, which is how the tests capture events exactly as the files get them.
    /// When an OTLP endpoint is configured (<see cref="ApexPostTelemetry.EndpointSetting"/>), the sinks logger also
    /// sends the events there, with their trace and span IDs, so the dashboard shows each trace's logs.
    /// </para>
    /// </summary>
    public static WebApplicationBuilder AddApexPostLogging(this WebApplicationBuilder builder, string applicationName, LogUserProperties user)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(user);
        var otlpEndpoint = ApexPostTelemetry.OtlpEndpoint(builder.Configuration);
        builder.Services.AddSerilog(
            (services, configuration) =>
            {
                var serilog = builder.Configuration.GetSection("Serilog").AsEnumerable().ToList();
                var sinks = new LoggerConfiguration()
                    .ReadFrom.Configuration(Subset(serilog, levels: false))
                    .ReadFrom.Services(services);
                if (otlpEndpoint is not null)
                {
                    sinks.WriteTo.OpenTelemetry(options =>
                    {
                        options.Endpoint = otlpEndpoint.ToString();
                        options.Protocol = OtlpProtocol.Grpc;
                        options.ResourceAttributes = new Dictionary<string, object> { ["service.name"] = applicationName };
                    });
                }

                Configure(
                    configuration.ReadFrom.Configuration(Subset(serilog, levels: true)),
                    applicationName,
                    services.GetRequiredService<IHostEnvironment>().EnvironmentName,
                    sinks.CreateLogger());
            },
            // Each host owns its logger and disposes it with its services; the static Log.Logger is left alone, so
            // hosts that run side by side (the integration tests) never close each other's logger.
            preserveStaticLogger: true,
            writeToProviders: false);
        return builder;
    }

    /// <summary>
    /// The enrichers and the masking every ApexPost logger has, in front of <paramref name="sinks"/>. The masking
    /// enricher comes last, so it also sees the properties the others add; the exception is masked on the way to the
    /// sinks. Tests use this method to build a logger that masks exactly as the apps do.
    /// </summary>
    public static LoggerConfiguration Configure(LoggerConfiguration configuration, string applicationName, string environmentName, ILogEventSink sinks)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithProperty(EnvironmentProperty, environmentName)
            .Enrich.WithProperty(ApplicationProperty, applicationName)
            .Destructure.With<SensitiveDataDestructuringPolicy>()
            .Enrich.With<SensitiveDataMaskingEnricher>()
            .WriteTo.Sink(new SensitiveExceptionSink(sinks));
    }

    // The levels go to the front logger only: the sinks logger gets no MinimumLevel, so its default (Information)
    // would drop Debug events the front let through; it is set to Verbose instead, and passes on all it receives.
    private static IConfiguration Subset(List<KeyValuePair<string, string?>> serilog, bool levels)
    {
        var selected = serilog.Where(setting => IsLevel(setting.Key) == levels).ToList();
        if (!levels) selected.Add(new("Serilog:MinimumLevel:Default", nameof(LogEventLevel.Verbose)));
        return new ConfigurationBuilder().AddInMemoryCollection(selected).Build();
    }

    private static bool IsLevel(string key) =>
        key.Equals("Serilog:MinimumLevel", StringComparison.OrdinalIgnoreCase) || key.StartsWith("Serilog:MinimumLevel:", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// First in the pipeline: the correlation ID, then one structured event per request (method, path without the
    /// query string, status, elapsed time, correlation ID, user ID and role). Health probes are logged at Verbose,
    /// server errors at Error.
    /// </summary>
    public static IApplicationBuilder UseApexPostRequestLogging(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var user = app.ApplicationServices.GetRequiredService<LogUserProperties>();
        app.UseMiddleware<CorrelationIdMiddleware>();
        var logger = app.ApplicationServices.GetRequiredService<Serilog.ILogger>();
        return app.UseSerilogRequestLogging(options =>
        {
            // The host's own logger: without it the middleware writes to the static Log.Logger, which this host
            // leaves alone (see AddApexPostLogging).
            options.Logger = logger;
            options.GetLevel = Level;
            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                foreach (var (name, value) in user.Read(context.User)) diagnostics.Set(name, value);
            };
        });
    }

    /// <summary>After <c>UseAuthentication</c>: the user's ID and role on every event the request writes.</summary>
    public static IApplicationBuilder UseApexPostLogUser(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseMiddleware<LogUserMiddleware>();
    }

    private static LogEventLevel Level(HttpContext context, double elapsedMilliseconds, Exception? exception) =>
        exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError ? LogEventLevel.Error
        : context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase) ? LogEventLevel.Verbose
        : LogEventLevel.Information;
}

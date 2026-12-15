using ApexPost.Observability.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ApexPost.Observability.Telemetry;

/// <summary>
/// OpenTelemetry for the API and the Web app (OBSERVABILITY.md §7): traces and metrics from ASP.NET Core, HttpClient,
/// SQL Server and the app's own sources, exported over OTLP when an endpoint is configured. The masked Serilog events
/// go to the same endpoint (<see cref="ApexPostLogging"/>), so one trace ID links the request, its spans and its logs.
/// <para>
/// The instrumentation is always on, so every request has a trace ID and the tests can see the spans. Only the export
/// depends on <see cref="EndpointSetting"/>: without it, nothing leaves the process.
/// </para>
/// </summary>
public static class ApexPostTelemetry
{
    /// <summary>The OTLP (gRPC) endpoint, for example http://localhost:4317 for the Aspire Dashboard.</summary>
    public const string EndpointSetting = "Telemetry:OtlpEndpoint";

    /// <summary>OpenTelemetry's own variable, used when <see cref="EndpointSetting"/> is not set.</summary>
    public const string StandardEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>The configured OTLP endpoint, or null when telemetry is not exported.</summary>
    public static Uri? OtlpEndpoint(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var (setting, value) = string.IsNullOrWhiteSpace(configuration[EndpointSetting])
            ? (StandardEndpointVariable, configuration[StandardEndpointVariable])
            : (EndpointSetting, configuration[EndpointSetting]);
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var endpoint) || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException($"{setting} must be an http:// or https:// URL such as http://localhost:4317.");
        }

        return endpoint;
    }

    /// <summary>
    /// Traces and metrics for this app. <paramref name="sources"/> are the app's own span sources and meters, such as
    /// ApexPost.Tracking.
    /// </summary>
    public static WebApplicationBuilder AddApexPostTelemetry(this WebApplicationBuilder builder, string serviceName, params string[] sources)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var endpoint = OtlpEndpoint(builder.Configuration);
        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName, serviceVersion: typeof(ApexPostTelemetry).Assembly.GetName().Version?.ToString())
                .AddAttributes([new("deployment.environment.name", builder.Environment.EnvironmentName)]))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(sources)
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        // Health probes would bury the real traffic.
                        options.Filter = context => !context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);
                        // The exception is recorded masked, never as it was thrown (SECURITY-FINDINGS.md SF-16).
                        options.RecordException = false;
                        options.EnrichWithException = (activity, exception) => SensitiveDataActivityProcessor.AddMaskedException(activity, exception);
                    })
                    .AddHttpClientInstrumentation(options =>
                    {
                        options.RecordException = false;
                        options.EnrichWithException = (activity, exception) => SensitiveDataActivityProcessor.AddMaskedException(activity, exception);
                    })
                    // The SQL text is recorded (EF Core sends parameters, so it holds no values); the parameters are not.
                    .AddSqlClientInstrumentation(options => options.RecordException = false)
                    // Before any exporter: what leaves the process is masked like the logs.
                    .AddProcessor(new SensitiveDataActivityProcessor());
                if (endpoint is not null) tracing.AddOtlpExporter(options => Export(options, endpoint));
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(sources)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();
                if (endpoint is not null) metrics.AddOtlpExporter(options => Export(options, endpoint));
            });
        return builder;
    }

    private static void Export(OtlpExporterOptions options, Uri endpoint)
    {
        options.Endpoint = endpoint;
        options.Protocol = OtlpExportProtocol.Grpc;
    }
}

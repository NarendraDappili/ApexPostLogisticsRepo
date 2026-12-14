using System.Diagnostics;
using ApexPost.Observability.Logging;
using ApexPost.Observability.Telemetry;
using Microsoft.Extensions.Configuration;

namespace ApexPost.UnitTests.Observability;

/// <summary>
/// OBSERVABILITY.md §5 and §7 for spans: what leaves the process over OTLP is masked like the logs. The processor runs
/// before any exporter; exceptions are added already masked. Plus the setting that decides whether anything is exported.
/// </summary>
public sealed class TelemetryMaskingTests : IDisposable
{
    private readonly ActivitySource _source = new("ApexPost.UnitTests.Telemetry." + Guid.NewGuid().ToString("N"));
    private readonly ActivityListener _listener;

    public TelemetryMaskingTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => ReferenceEquals(source, _source),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _source.Dispose();
    }

    [Fact]
    public void A_span_ending_has_its_secrets_and_personal_data_masked_and_the_client_address_dropped()
    {
        using var span = _source.StartActivity("INSERT ApexPostDb")!;
        span.SetTag("db.query.text", "SET NOCOUNT ON; INSERT INTO [Staff] ([Email]) VALUES (@p0);");
        span.SetTag("db.response.status_code", "2601");
        span.SetTag("apexpost.api_key", "partner-key-not-exported");
        span.SetTag("http.request.header.authorization", "Bearer abc123-opaque-token");
        span.SetTag("client.address", "203.0.113.7");
        span.SetTag("apexpost.note", "sent to ama.mensah@example.test");
        span.SetStatus(ActivityStatusCode.Error, "Cannot insert duplicate key row in object 'dbo.Staff' with unique index 'UX_Staff_Email'. The duplicate key value is (ama.mensah@example.test).");

        new SensitiveDataActivityProcessor().OnEnd(span);

        Assert.Equal("SET NOCOUNT ON; INSERT INTO [Staff] ([Email]) VALUES (@p0);", span.GetTagItem("db.query.text"));
        Assert.Equal("2601", span.GetTagItem("db.response.status_code"));
        Assert.Equal((SensitiveData.Mask, SensitiveData.Mask), (span.GetTagItem("apexpost.api_key"), span.GetTagItem("http.request.header.authorization")));
        Assert.Null(span.GetTagItem("client.address"));
        Assert.Equal("sent to ***@example.test", span.GetTagItem("apexpost.note"));
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.EndsWith("The duplicate key value is ***.", span.StatusDescription, StringComparison.Ordinal);
    }

    [Fact]
    public void An_exception_is_recorded_with_its_real_type_and_a_masked_message_and_stack()
    {
        using var span = _source.StartActivity("POST StaffAdmin/Create")!;
        Exception failure;
        try
        {
            throw new InvalidOperationException("Saving failed.", new InvalidOperationException("The duplicate key value is (ama.mensah@example.test)."));
        }
        catch (InvalidOperationException caught)
        {
            failure = caught;
        }

        SensitiveDataActivityProcessor.AddMaskedException(span, failure);

        var recorded = Assert.Single(span.Events);
        var tags = recorded.Tags.ToDictionary(tag => tag.Key, tag => tag.Value as string);
        Assert.Equal(("exception", typeof(InvalidOperationException).FullName, "Saving failed."), (recorded.Name, tags["exception.type"], tags["exception.message"]));
        Assert.Contains("The duplicate key value is ***.", tags["exception.stacktrace"], StringComparison.Ordinal);
        Assert.DoesNotContain("ama.mensah", tags["exception.stacktrace"], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CourierId", "apexpost.courier_id")]
    [InlineData("StaffId", "apexpost.staff_id")]
    [InlineData("Role", "apexpost.role")]
    public void The_user_properties_become_span_tags_in_opentelemetry_style(string property, string tag) => Assert.Equal(tag, LogUserMiddleware.TagName(property));

    [Theory]
    [InlineData("nothing set", null, null, null)]
    [InlineData("the app setting", "http://localhost:4317", null, "http://localhost:4317/")]
    [InlineData("OpenTelemetry's own variable", null, "http://collector.internal:4317", "http://collector.internal:4317/")]
    [InlineData("the app setting wins", "http://localhost:4317", "http://collector.internal:4317", "http://localhost:4317/")]
    public void Telemetry_is_exported_only_to_a_configured_endpoint(string why, string? setting, string? variable, string? expected)
    {
        var configuration = Configuration((ApexPostTelemetry.EndpointSetting, setting), (ApexPostTelemetry.StandardEndpointVariable, variable));

        Assert.True(expected == ApexPostTelemetry.OtlpEndpoint(configuration)?.ToString(), why);
    }

    [Theory]
    [InlineData("localhost:4317")]
    [InlineData("ftp://localhost:4317")]
    [InlineData("not a url")]
    public void A_malformed_endpoint_stops_the_start_and_names_the_setting(string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ApexPostTelemetry.OtlpEndpoint(Configuration((ApexPostTelemetry.EndpointSetting, value))));

        Assert.Equal("Telemetry:OtlpEndpoint must be an http:// or https:// URL such as http://localhost:4317.", exception.Message);
    }

    private static IConfiguration Configuration(params (string Key, string? Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.Select(setting => new KeyValuePair<string, string?>(setting.Key, setting.Value))).Build();
}

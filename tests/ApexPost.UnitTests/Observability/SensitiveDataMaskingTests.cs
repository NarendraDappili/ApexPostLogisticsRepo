using ApexPost.Observability.Logging;
using Serilog;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;

namespace ApexPost.UnitTests.Observability;

/// <summary>
/// OBSERVABILITY.md, "What is never logged": a logger set up exactly as the API's and the Web app's
/// (<see cref="ApexPostLogging.Configure"/>) writes no password, token, API key or personal data to any sink. Each test
/// logs the secret the way code could plausibly log it and reads what the sink received.
/// </summary>
public sealed class SensitiveDataMaskingTests
{
    private const string Jwt = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJ0ZXN0LXVzZXIifQ.c2lnbmF0dXJlLXBhcnQ";

    [Theory]
    [InlineData("Password")]
    [InlineData("NewPassword")]
    [InlineData("AccessToken")]
    [InlineData("refresh_token")]
    [InlineData("X-Api-Key")]
    [InlineData("Authorization")]
    [InlineData("Cookie")]
    [InlineData("ConnectionString")]
    [InlineData("RecipientName")]
    [InlineData("recipientAddress")]
    [InlineData("RecipientPhone")]
    [InlineData("Email")]
    [InlineData("DocumentNumber")]
    [InlineData("DeliveryAddress")]
    public void Secrets_and_personal_data_are_recognised_by_name(string name) => Assert.True(SensitiveData.IsSensitiveName(name));

    // The IDs and facts the logs are for stay readable: the IP address is kept on purpose (SECURITY-FINDINGS SF-14).
    [Theory]
    [InlineData("StaffCode")]
    [InlineData("CourierId")]
    [InlineData("TrackingNumber")]
    [InlineData("CorrelationId")]
    [InlineData("RemoteIpAddress")]
    [InlineData("RequestPath")]
    [InlineData("ProductName")]
    [InlineData("Role")]
    [InlineData("address")] // Kestrel's "Now listening on: {address}" is a URL; masking it hid where the app listened.
    public void Identifiers_and_request_facts_are_not_sensitive(string name) => Assert.False(SensitiveData.IsSensitiveName(name));

    [Fact]
    public void A_secret_passed_as_a_message_property_is_masked_and_the_rest_is_kept()
    {
        var events = Capture(logger => logger.Information(
            "Sign-in by {StaffCode} with {Password} and {AccessToken} for {RecipientName}", "STF-CLERK-01", "hunter2-not-logged", Jwt, "Ama Mensah"));

        var logged = Assert.Single(events);
        Assert.Equal(("STF-CLERK-01", SensitiveData.Mask, SensitiveData.Mask, SensitiveData.Mask),
            (Text(logged, "StaffCode"), Text(logged, "Password"), Text(logged, "AccessToken"), Text(logged, "RecipientName")));
        AssertNothingSecret(logged, "hunter2-not-logged", Jwt, "Ama Mensah");
    }

    [Fact]
    public void A_destructured_object_has_its_sensitive_properties_masked_at_any_depth()
    {
        var shipment = new
        {
            TrackingNumber = "APX-12345678",
            RecipientName = "Ama Mensah",
            RecipientAddress = "12 Harbour Road",
            Courier = new { CourierId = "CR-1042", ApiKey = "partner-key-not-logged" },
        };

        var logged = Assert.Single(Capture(logger => logger.Information("Created {@Shipment}", shipment)));

        var structure = Assert.IsType<StructureValue>(logged.Properties["Shipment"]);
        var courier = Assert.IsType<StructureValue>(Property(structure, "Courier"));
        Assert.Equal(("APX-12345678", SensitiveData.Mask, SensitiveData.Mask, "CR-1042", SensitiveData.Mask),
            (Text(Property(structure, "TrackingNumber")), Text(Property(structure, "RecipientName")), Text(Property(structure, "RecipientAddress")),
             Text(Property(courier, "CourierId")), Text(Property(courier, "ApiKey"))));
        AssertNothingSecret(logged, "Ama Mensah", "12 Harbour Road", "partner-key-not-logged");
    }

    [Fact]
    public void The_policy_never_reads_a_sensitive_property()
    {
        var logged = Assert.Single(Capture(logger => logger.Information("Request {@Request}", new SignInRequest("STF-CLERK-01"))));

        Assert.Equal(SensitiveData.Mask, Text(Property(Assert.IsType<StructureValue>(logged.Properties["Request"]), "Password")));
    }

    [Fact]
    public void Tokens_inside_free_text_are_masked_wherever_they_appear()
    {
        var logged = Assert.Single(Capture(logger => logger.Warning(
            "Upstream said {Detail}", $"token {Jwt} was refused; the header was Authorization: Bearer abc123-opaque-token")));

        Assert.Equal("token *** was refused; the header was Authorization: Bearer ***", Text(logged, "Detail"));
        AssertNothingSecret(logged, "eyJhbGci", "abc123-opaque-token");
    }

    [Fact]
    public void An_email_address_keeps_only_its_domain()
    {
        var logged = Assert.Single(Capture(logger => logger.Information("Simulated notification to {Recipient}", "ama.mensah@example.test")));

        Assert.Equal("***@example.test", Text(logged, "Recipient"));
    }

    [Fact]
    public void Header_and_form_collections_are_masked_by_key()
    {
        var headers = new Dictionary<string, string>
        {
            ["Authorization"] = "Basic dXNlcjpwYXNz",
            ["X-Api-Key"] = "partner-key-not-logged",
            ["Accept"] = "application/json",
        };

        var logged = Assert.Single(Capture(logger => logger.Information("Headers {@Headers}", headers)));

        var values = Assert.IsType<DictionaryValue>(logged.Properties["Headers"]).Elements.ToDictionary(element => (string)element.Key.Value!, element => Text(element.Value));
        Assert.Equal(("***", "***", "application/json"), (values["Authorization"], values["X-Api-Key"], values["Accept"]));
        AssertNothingSecret(logged, "dXNlcjpwYXNz", "partner-key-not-logged");
    }

    [Fact]
    public void Properties_pushed_on_the_log_context_are_masked_too()
    {
        var logged = Assert.Single(Capture(logger =>
        {
            using (LogContext.PushProperty("ApiKey", "partner-key-not-logged"))
            {
                logger.Information("Partner call");
            }
        }));

        Assert.Equal(SensitiveData.Mask, Text(logged, "ApiKey"));
    }

    // The messages SQL Server really sends when a statement carries personal data (seen in the test runs' log files
    // before this masking existed: the Web suite's duplicate staff email).
    [Theory]
    [InlineData("a duplicate key", "Cannot insert duplicate key row in object 'dbo.Staff' with unique index 'UX_Staff_Email'. The duplicate key value is (ama.mensah@example.test).", "The duplicate key value is ***.", "ama.mensah")]
    [InlineData("a composite duplicate key", "Cannot insert duplicate key row in object 'dbo.Shipments' with unique index 'UX_Recipient'. The duplicate key value is (Ama Mensah, 12 Harbour Road).", "The duplicate key value is ***.", "Harbour")]
    [InlineData("a truncated value", "String or binary data would be truncated in table 'ApexPostDb.dbo.Shipments', column 'RecipientName'. Truncated value: 'Ama Mens'.", "Truncated value: ***.", "Ama Mens")]
    [InlineData("a failed conversion", "Conversion failed when converting the nvarchar value '12 Harbour Road' to data type int.", "converting the nvarchar value *** to data type int.", "Harbour")]
    public void Data_that_a_SQL_Server_error_quotes_is_masked(string why, string message, string expected, string secret)
    {
        var masked = SensitiveData.MaskText(message);

        Assert.True(masked.Contains(expected, StringComparison.Ordinal), $"{why}: {masked}");
        Assert.DoesNotContain(secret, masked, StringComparison.Ordinal);
    }

    [Fact]
    public void An_exception_whose_text_holds_personal_data_is_written_masked_with_its_type_and_stack()
    {
        var failure = Thrown(new InvalidOperationException("An error occurred while saving the entity changes.",
            new InvalidOperationException("The duplicate key value is (ama.mensah@example.test).")));

        var logged = Assert.Single(Capture(logger => logger.Error(failure, "Saving {TrackingNumber} failed", "APX-12345678")));

        var written = Assert.IsType<MaskedException>(logged.Exception).ToString();
        Assert.Equal(typeof(InvalidOperationException).FullName, ((MaskedException)logged.Exception!).OriginalType);
        Assert.StartsWith("System.InvalidOperationException: An error occurred while saving the entity changes.", written, StringComparison.Ordinal);
        Assert.Contains("The duplicate key value is ***.", written, StringComparison.Ordinal);
        Assert.Contains(nameof(Thrown), written, StringComparison.Ordinal);
        Assert.DoesNotContain("ama.mensah", written, StringComparison.Ordinal);
        Assert.Equal("APX-12345678", Text(logged, "TrackingNumber"));
    }

    [Fact]
    public void An_exception_with_nothing_sensitive_reaches_the_sinks_as_it_was_thrown()
    {
        var failure = Thrown(new TimeoutException("The courier API did not answer within 10 seconds."));

        var logged = Assert.Single(Capture(logger => logger.Warning(failure, "Courier sync failed")));

        Assert.Same(failure, logged.Exception);
    }

    [Fact]
    public void Every_event_says_which_application_environment_and_machine_wrote_it()
    {
        var logged = Assert.Single(Capture(logger => logger.Information("Started")));

        Assert.Equal(("ApexPost.UnitTests", "Testing"), (Text(logged, ApexPostLogging.ApplicationProperty), Text(logged, ApexPostLogging.EnvironmentProperty)));
        Assert.Equal(Environment.MachineName, Text(logged, "MachineName"));
    }

    private static List<LogEvent> Capture(Action<ILogger> write)
    {
        var sink = new ListSink();
        using var logger = ApexPostLogging.Configure(new LoggerConfiguration(), "ApexPost.UnitTests", "Testing", sink).CreateLogger();
        write(logger);
        return sink.Events;
    }

    // Nothing the sink could write (the rendered message or any property, at any depth) holds the secret.
    private static void AssertNothingSecret(LogEvent logged, params string[] secrets)
    {
        var written = logged.RenderMessage() + " " + string.Join(" ", logged.Properties.Select(property => property.Value.ToString()));
        Assert.All(secrets, secret => Assert.DoesNotContain(secret, written, StringComparison.Ordinal));
    }

    // An exception with a stack trace, as the sinks would get it.
    private static Exception Thrown(Exception exception)
    {
        try
        {
            throw exception;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }

    private static LogEventPropertyValue Property(StructureValue structure, string name) => structure.Properties.Single(property => property.Name == name).Value;

    private static string? Text(LogEvent logged, string name) => Text(logged.Properties[name]);

    private static string? Text(LogEventPropertyValue value) => Assert.IsType<ScalarValue>(value).Value?.ToString();

    private sealed class ListSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }

    private sealed class SignInRequest(string staffId)
    {
        public string StaffId { get; } = staffId;

        // An instance property on purpose: destructuring reads instance properties only, so a static one would not prove
        // that the policy skips it.
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Must be an instance property for the destructuring policy to meet it.")]
        public string Password => throw new InvalidOperationException("The password was read.");
    }
}

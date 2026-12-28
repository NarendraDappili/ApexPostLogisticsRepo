using System.Net;
using ApexPost.Api.IntegrationTests.Endpoints;
using ApexPost.Api.IntegrationTests.Hosting;
using ApexPost.Api.Security;
using ApexPost.Observability.Logging;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Serilog.Events;

namespace ApexPost.Api.IntegrationTests.Security;

/// <summary>
/// A5 (OBSERVABILITY.md): the API writes one structured event per request, carrying the correlation ID, the courier
/// and the roles but no name, and no token, API key or recipient detail reaches any sink. The test sink sees the
/// events after masking, exactly as the console and the file do.
/// </summary>
[Collection(SqlApiCollection.Name)]
public sealed class StructuredLoggingTests(SqlApiFactory factory)
{
    private const string RequestTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

    [Fact]
    public async Task Each_request_is_one_event_with_the_callers_correlation_id_courier_and_roles()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = WithLogs(logs);
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/shipments?page=1&pageSize=5");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "corr-structured-logging-01");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("corr-structured-logging-01", Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName)));
        var completed = Assert.Single(RequestEvents(logs));
        Assert.Equal(LogEventLevel.Information, completed.Level);
        Assert.Equal(("GET", "/api/v1/shipments", "200"), (Text(completed, "RequestMethod"), Text(completed, "RequestPath"), Text(completed, "StatusCode")));
        Assert.Equal(("corr-structured-logging-01", TestTokens.CourierId, "Admin,Courier"), (Text(completed, "CorrelationId"), Text(completed, "CourierId"), Text(completed, "Role")));
        Assert.Equal(("ApexPost.Api", "Development", Environment.MachineName),
            (Text(completed, ApexPostLogging.ApplicationProperty), Text(completed, ApexPostLogging.EnvironmentProperty), Text(completed, "MachineName")));
        // The token's subject is not an ID anyone needs in a log, and its claims are never copied in wholesale.
        Assert.DoesNotContain(logs.Events, logged => logged.Properties.ContainsKey("sub") || logged.Properties.ContainsKey("Claims"));
        // Everything the request wrote, the database commands included, can be found by its correlation ID.
        Assert.All(logs.Events.Where(logged => logged.Properties.ContainsKey("RequestId")),
            logged => Assert.Equal("corr-structured-logging-01", Text(logged, "CorrelationId")));
    }

    [Fact]
    public async Task Without_a_correlation_header_the_trace_id_is_used_and_returned()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = WithLogs(logs);
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/api/v1/shipments?page=1&pageSize=5");

        var returned = Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName));
        Assert.Matches("^[0-9a-f]{32}$", returned);
        Assert.Equal(returned, Text(Assert.Single(RequestEvents(logs)), "CorrelationId"));
    }

    [Fact]
    public async Task An_invalid_correlation_header_is_not_logged_or_echoed()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = WithLogs(logs);
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/shipments?page=1&pageSize=5");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, "<script>alert(1)</script>");

        using var response = await client.SendAsync(request);

        var returned = Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName));
        Assert.Matches("^[0-9a-f]{32}$", returned);
        Assert.DoesNotContain(logs.Events, logged => Written(logged).Contains("<script>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task No_token_api_key_or_recipient_detail_is_written_to_any_sink()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = WithLogs(logs);
        var number = SqlApiFactory.NextTrackingNumber();
        string bearer;
        using (var staff = host.CreateClient())
        {
            bearer = staff.DefaultRequestHeaders.Authorization!.Parameter!;
            staff.DefaultRequestHeaders.Add(CorrelationIdMiddleware.HeaderName, "corr-structured-logging-02");
            Assert.Equal(HttpStatusCode.Created, (await staff.CreateAsync(number)).StatusCode);
            // The data-change audit of that insert is found by the same ID as the request's log events.
            var audit = Assert.Single(logs.Events, logged => logged.MessageTemplate.Text.StartsWith("Audit data change", StringComparison.Ordinal)
                && Text(logged, "RecordKey") == $"TrackingNumber={number}");
            Assert.Equal("corr-structured-logging-02", Text(audit, "CorrelationId"));
            // A request that fails validation echoes nothing it was sent into the log either.
            Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsync("/api/v1/shipments", ApiClient.RawJson(
                """{ "trackingNumber": "bad", "recipientName": "Ama Mensah", "recipientAddress": "12 Harbour Road", "recipientPhone": "+44 20 7946 0000" }"""))).StatusCode);
        }

        using (var partner = host.CreateClient())
        {
            partner.DefaultRequestHeaders.Authorization = null;
            partner.DefaultRequestHeaders.Add(PartnerApiKeyFilter.HeaderName, TestPartnerKeys.NorthwindKey);
            Assert.Equal(HttpStatusCode.OK, (await partner.GetAsync($"/api/v2/partner/shipments/{number}")).StatusCode);
        }

        // The requests were logged: the check below is not passing on an empty log.
        Assert.Equal(3, RequestEvents(logs).Count);
        string[] secrets = [bearer, bearer[..20], TestPartnerKeys.NorthwindKey, "Ama Mensah", "12 Harbour Road", "+44 20 7946 0000"];
        Assert.All(logs.Events, logged => Assert.All(secrets, secret => Assert.DoesNotContain(secret, Written(logged), StringComparison.Ordinal)));
        Assert.DoesNotContain(logs.Events, logged => RecipientPhoneTrace.IsIn(Written(logged)));
    }

    private WebApplicationFactory<Program> WithLogs(CapturingLoggerProvider logs) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(logs.AddTo));

    private static List<LogEvent> RequestEvents(CapturingLoggerProvider logs) =>
        [.. logs.Events.Where(logged => logged.MessageTemplate.Text == RequestTemplate)];

    private static string? Text(LogEvent logged, string name) =>
        logged.Properties.TryGetValue(name, out var value) && value is ScalarValue scalar ? Convert.ToString(scalar.Value, System.Globalization.CultureInfo.InvariantCulture) : null;

    // All a sink could write for the event: the message, every property at any depth and the exception.
    private static string Written(LogEvent logged) =>
        string.Join(" ", [logged.RenderMessage(), .. logged.Properties.Select(property => $"{property.Key}={property.Value}"), logged.Exception?.ToString() ?? ""]);
}

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using ApexPost.Observability.Logging;
using ApexPost.TestSupport;
using Serilog.Events;

namespace ApexPost.Web.IntegrationTests;

/// <summary>
/// A5 (OBSERVABILITY.md) for the staff app: each request is one structured event with the correlation ID, the staff
/// ID and role but not the staff member's name, and no password, antiforgery token, cookie or personal detail typed
/// into a form reaches any sink. The test sink sees the events after masking, exactly as the console and the file do.
/// </summary>
public sealed partial class StructuredLoggingTests
{
    private const string RequestTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

    [Fact]
    public async Task A_signed_in_request_is_logged_with_the_staff_id_role_and_correlation_id()
    {
        await using var factory = new AuthWebApplicationFactory();
        await factory.SeedAsync();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Redirect, (await SignInAsync(client, "STF-CLERK-01", AuthWebApplicationFactory.TestPassword)).StatusCode);

        using var response = await client.GetAsync("/Branch/Dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var correlationId = Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName));
        var completed = Assert.Single(factory.LogEvents, logged => logged.MessageTemplate.Text == RequestTemplate && Text(logged, "RequestPath") == "/Branch/Dashboard");
        Assert.Equal(("GET", "200", correlationId), (Text(completed, "RequestMethod"), Text(completed, "StatusCode"), Text(completed, "CorrelationId")));
        Assert.Equal(("STF-CLERK-01", "CounterClerk", "ApexPost.Web"), (Text(completed, "StaffId"), Text(completed, "Role"), Text(completed, ApexPostLogging.ApplicationProperty)));
        // Before sign-in there is no one to name: the login page's own request has no staff ID.
        Assert.All(factory.LogEvents.Where(logged => logged.MessageTemplate.Text == RequestTemplate && Text(logged, "RequestMethod") == "GET" && Text(logged, "RequestPath") == "/Account/Login"),
            logged => Assert.False(logged.Properties.ContainsKey("StaffId")));
    }

    [Fact]
    public async Task No_password_token_cookie_or_staff_detail_is_written_to_any_sink()
    {
        await using var factory = new AuthWebApplicationFactory();
        await factory.SeedAsync();
        using var admin = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(admin, "STF-ADMIN-01", "a-wrong-password-for-logging")).StatusCode);
        using var signedIn = await SignInAsync(admin, "STF-ADMIN-01", AuthWebApplicationFactory.TestPassword);
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        var authCookie = signedIn.Headers.GetValues("Set-Cookie").Select(header => header.Split(';')[0].Split('=', 2)[1]).OrderByDescending(value => value.Length).First();
        var token = await GetAntiforgeryTokenAsync(admin, "/StaffAdmin/Create");

        // The two attempts below run in a trace of their own. OpenTelemetry hears every span in the process, including
        // those of other test classes running at the same time, so the span checks count only this trace.
        var trace = ActivityTraceId.CreateRandom();
        var created = await PostInTraceAsync(admin, "/StaffAdmin/Create", trace, new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("StaffId", "STF-LOG-01"), new("Name", "Logging Check Clerk"),
            new("Email", "logging.check@example.test"), new("Role", "0"), new("BranchCode", "BR-NORTH"), new("Password", "logging-check-password") ]));

        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        // The same email again: SQL Server refuses it with "The duplicate key value is (logging.check@example.test)",
        // and EF Core logs that exception at Error before the app turns it into a 409 on the form.
        token = await GetAntiforgeryTokenAsync(admin, "/StaffAdmin/Create");
        var duplicate = await PostInTraceAsync(admin, "/StaffAdmin/Create", trace, new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("StaffId", "STF-LOG-02"), new("Name", "Logging Check Clerk"),
            new("Email", "logging.check@example.test"), new("Role", "0"), new("BranchCode", "BR-NORTH"), new("Password", "logging-check-password") ]));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        // The requests and the database error were logged: the check below is not passing on an empty log.
        Assert.Equal(2, factory.LogEvents.Count(logged => logged.MessageTemplate.Text == RequestTemplate && Text(logged, "RequestMethod") == "POST" && Text(logged, "RequestPath") == "/Account/Login"));
        Assert.Contains(factory.LogEvents, logged => logged.MessageTemplate.Text == RequestTemplate && Text(logged, "RequestPath") == "/StaffAdmin/Create" && Text(logged, "StatusCode") == "302");
        Assert.Contains(factory.LogEvents, logged => logged.Exception is MaskedException masked && masked.ToString().Contains("The duplicate key value is ***", StringComparison.Ordinal));
        string[] secrets = [AuthWebApplicationFactory.TestPassword, "a-wrong-password-for-logging", "logging-check-password", token, authCookie, "Logging Check Clerk", "logging.check", "Test Administrator", "admin@example.test"];
        Assert.All(factory.LogEvents, logged => Assert.All(secrets, secret => Assert.DoesNotContain(secret, Written(logged), StringComparison.Ordinal)));
        // The same holds for the trace (OBSERVABILITY.md §7): the spans of all these requests and of the refused
        // INSERT, as OTLP would send them, carry no secret either. Both INSERTs into Staff are there, as SQL text without
        // parameter values. (SQL Server reports the duplicate while EF Core reads the batch results, after SqlClient has
        // closed the command span, so that span is not marked as an error; the request span shows the 409.)
        await factory.Spans.WaitForAsync(exported => exported.Count(span => span.Kind == ActivityKind.Server && span.DisplayName.StartsWith("POST", StringComparison.Ordinal)) >= 4);
        var spans = factory.Spans.Snapshot();
        Assert.Contains(spans, span => span.TraceId == trace && span.Kind == ActivityKind.Server && span.GetTagItem("http.response.status_code") is 409);
        Assert.Equal(2, spans.Count(span => span.TraceId == trace && span.Kind == ActivityKind.Client && span.DisplayName.Contains("[Staff]", StringComparison.Ordinal) && span.GetTagItem("db.query.text") is string text && text.Contains("INSERT INTO [Staff]", StringComparison.Ordinal)));
        Assert.All(spans, span => Assert.All(secrets, secret => Assert.DoesNotContain(secret, ExportedSpans.Exported(span), StringComparison.Ordinal)));
    }

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string staffId, string password)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Login");
        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("StaffId", staffId), new("Password", password) ]));
    }

    // A W3C traceparent the app continues, so the request and its SQL spans join the given trace.
    private static async Task<HttpResponseMessage> PostInTraceAsync(HttpClient client, string path, ActivityTraceId trace, HttpContent content)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        request.Headers.Add("traceparent", $"00-{trace.ToHexString()}-{ActivitySpanId.CreateRandom().ToHexString()}-01");
        return await client.SendAsync(request);
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
    {
        var page = await client.GetStringAsync(path);
        var token = AntiforgeryField().Match(page).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(token), $"No antiforgery token on {path}.");
        return token;
    }

    private static string? Text(LogEvent logged, string name) =>
        logged.Properties.TryGetValue(name, out var value) && value is ScalarValue scalar ? Convert.ToString(scalar.Value, CultureInfo.InvariantCulture) : null;

    // All a sink could write for the event: the message, every property at any depth and the exception.
    private static string Written(LogEvent logged) =>
        string.Join(" ", [logged.RenderMessage(), .. logged.Properties.Select(property => $"{property.Key}={property.Value}"), logged.Exception?.ToString() ?? ""]);

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();
}

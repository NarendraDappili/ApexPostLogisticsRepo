using ApexPost.Api.Composition;
using ApexPost.Api.Errors;
using ApexPost.Api.Idempotency;
using ApexPost.Api.OpenApi;
using ApexPost.Api.Routing;
using ApexPost.Api.Security;
using ApexPost.Api.Validation;
using ApexPost.Application.Tracking;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Rewrite;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Observability.Logging;
using ApexPost.Observability.Telemetry;

var builder = WebApplication.CreateBuilder(args);
// Serilog (OBSERVABILITY.md): levels and sinks from the Serilog section of the configuration; enrichers, the
// correlation ID and the masking of tokens, keys and personal data in code. A courier is identified by courierId,
// never by name: the token's sub and name claims are not logged.
builder.AddApexPostLogging("ApexPost.Api", new LogUserProperties(ApiRoles.CourierIdClaim, "CourierId"));
// Week 6, S6: OpenTelemetry traces and metrics (OBSERVABILITY.md §7), with the scan upload's own span and metrics.
// Exported over OTLP only when Telemetry:OtlpEndpoint is set (the "http-telemetry" launch profile does).
builder.AddApexPostTelemetry("ApexPost.Api", TrackingTelemetry.Name);

// The API works on the Week 3 SQL Server database. In Development the connection string is the same user-secret
// that ApexPost.Web reads (dotnet user-secrets set "ConnectionStrings:ApexPostDb" "..."); elsewhere it comes from
// deployment configuration. No connection string is committed.
var connectionString = builder.Configuration.GetConnectionString(ApexPostDesignTimeDbContextFactory.ConnectionStringName);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("ConnectionStrings:ApexPostDb is not configured. In Development set it with dotnet user-secrets; see README.md.");
}

// Validation errors are keyed and worded by the JSON names a client sends (recipientPhone, scans[0].scannedAtUtc),
// the same names the service uses for the errors it finds.
builder.Services.AddControllers(options =>
    {
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
        options.ModelMetadataDetailsProviders.Add(new JsonDisplayNameProvider());
        // Every DTO field states [Required] itself. The implicit rule would only add "The request field is required."
        // to every unreadable body, next to the error that says what is actually wrong.
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    // A body that is not valid JSON, or a value of the wrong type, is reported against its JSON path ("$.status") as
    // "The input was not valid." The serializer's own text names internal types such as ApexPost.Domain.Enums.
    .AddJsonOptions(options => options.AllowInputFormatterExceptionMessages = false);
// Every error response is ProblemDetails (application/problem+json) with the traceId and the request it answers.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Instance ??= $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}");
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
// {trackingNumber:trackingNumber} in a route template: anything that is not APX-######## never reaches an action.
builder.Services.Configure<RouteOptions>(options => options.SetParameterPolicy<TrackingNumberRouteConstraint>(TrackingNumberRouteConstraint.Name));
builder.Services.AddApexPostPersistence(connectionString);
// /api/v1 (deprecated, the Part B contract) and /api/v2. Both versions call the same ShipmentTrackingService; only
// their response DTOs differ.
builder.Services.AddApexPostApiVersioning();
// The built-in generator describes each version in its own document: /openapi/v1.json and /openapi/v2.json.
builder.Services.AddApexPostOpenApi();
// JWT bearer tokens (issuer, audience, lifetime, signature) from Authentication:Schemes:Bearer; every endpoint needs
// an authenticated caller unless it allows anonymous ones (SECURITY.md).
builder.Services.AddApexPostAuthentication(builder.Configuration);
// The partner route takes an API key instead (PartnerApi:Keys, user-secrets in Development; SECURITY.md).
builder.Services.AddPartnerApiKeys(builder.Configuration);
// Week 6, B1: the admin panel's sign-in, POST /api/v2/auth/token. The accounts are user names with PBKDF2 password
// hashes (AdminAccounts:Accounts, user-secrets in Development); the tokens are signed like every other bearer token;
// the attempts per client address are rate limited.
builder.Services.AddAdminAccounts(builder.Configuration);
builder.Services.AddSingleton<AccessTokenIssuer>();
builder.Services.AddSignInRateLimit(builder.Configuration);
// Transport security (SECURITY.md). Outside Development a plain-HTTP request is redirected with 308, which keeps the
// method and body and tells the client to use the https URL from now on; Development keeps the default 307. HSTS
// tells browsers to use HTTPS only for a year. No includeSubDomains or preload: those commit every subdomain and
// cannot be taken back quickly, which is a decision for whoever owns the domain.
builder.Services.AddHttpsRedirection(options =>
    options.RedirectStatusCode = builder.Environment.IsDevelopment() ? StatusCodes.Status307TemporaryRedirect : StatusCodes.Status308PermanentRedirect);
builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
// No "Server: Kestrel" header: it tells an attacker which server and, with its version, which flaws to try (SF-19).
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var app = builder.Build();
// Read the partner keys now, so a malformed key stops the start rather than the first partner request.
_ = app.Services.GetRequiredService<PartnerApiKeys>();
// The same for the admin accounts: a plain password where a hash belongs stops the start, with its reason.
_ = app.Services.GetRequiredService<AdminAccounts>();
// Before everything else: the correlation ID, then one structured event per request, which sees the final status
// code, including the one the exception handler below sets.
app.UseApexPostRequestLogging();
// No caching, no sniffing, no framing on any answer, errors included (ApiSecurityHeaders, SF-18).
app.UseApiSecurityHeaders();
// So an exception anywhere later in the pipeline becomes ProblemDetails through ApiExceptionHandler.
app.UseExceptionHandler();
// Not in Development: a browser would remember HSTS for localhost and refuse plain HTTP to every local app for a year.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
// Errors that end without a body (no route matches: 404; wrong method: 405) get a ProblemDetails body as well.
app.UseStatusCodePages();
// In every environment. It redirects only when it knows the HTTPS port (the https launch profile, or the deployment's
// https_port setting); a redirect cannot unsend a token that already went over HTTP, so a deployment should not
// listen on plain HTTP at all (SECURITY.md).
app.UseHttpsRedirection();
// Part B published /api/shipments without a version. Those URLs keep answering as v1, with v1's deprecation and
// sunset headers, until v1 is retired. A rewrite, not a second set of endpoints: it is not in any document. Routing
// must come after it, so the rewritten path is the one matched.
// Intakes (Week 10) came after v2, so /api/intakes, the address the brief gives them, answers as v2.
app.UseRewriter(new RewriteOptions()
    .AddRewrite("^api/shipments(/.*)?$", "api/v1/shipments$1", skipRemainingRules: true)
    .AddRewrite("^api/intakes/?$", "api/v2/intakes", skipRemainingRules: true));
app.UseRouting();
// After routing, so it knows which endpoint asked for a limit ([EnableRateLimiting] on the admin sign-in).
app.UseRateLimiter();
// Mapping an endpoint adds no middleware, so the endpoints below still run after authentication and authorization,
// which come last before them.
// A probe for the hosting platform, not part of the client contract, so it stays out of the OpenAPI document (and
// out of the generated client). It answers everyone, without a token.
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" })).ExcludeFromDescription().AllowAnonymous();
// Mapped before the Swagger UI below asks which API versions the controllers describe. The actions marked
// [RequirePartnerApiKey] get the endpoint filter that checks X-Api-Key.
app.MapControllers().RequirePartnerApiKeysWhereMarked();
// The documents and the Swagger UI page are served in Development only. Not publishing them elsewhere is a choice
// about what to publish, not a security control: every endpoint answers the same with or without them.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    // A stand-in for an identity provider; never mapped outside Development (SECURITY.md).
    app.MapDevelopmentTokens();
    // Swagger UI is only a viewer: it renders the built-in documents above and generates nothing itself. Its
    // document dropdown lists every API version, newest (and so the default) first: "v2", "v1 (deprecated)".
    app.UseSwaggerUI(options =>
    {
        foreach (var version in app.DescribeApiVersions().OrderByDescending(description => description.ApiVersion))
        {
            options.SwaggerEndpoint($"/openapi/{version.GroupName}.json", version.IsDeprecated ? $"{version.GroupName} (deprecated)" : version.GroupName);
        }
        options.RoutePrefix = "swagger";
        options.DocumentTitle = ApiDocumentInfoTransformer.Title;
        // Shows each operationId (the action's route name, and the method name in a generated client).
        options.DisplayOperationId();
    });
}
// After routing, so each endpoint's [Authorize] and [AllowAnonymous] are known, and after Swagger UI: the fallback
// policy (an authenticated caller) also applies to requests that match no endpoint, and the page that lets a
// developer enter a token cannot itself require one.
app.UseAuthentication();
// The courier ID and role on every event written from here on, including authorization failures.
app.UseApexPostLogUser();
app.UseAuthorization();
// Last before the endpoints (Week 10, OF5): a POST or PATCH with an Idempotency-Key is handled once. After
// authorization, so a refused request never reaches the key table.
app.UseMiddleware<IdempotencyMiddleware>();
await app.RunAsync();

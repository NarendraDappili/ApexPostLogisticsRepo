using ApexPost.Application.Abstractions;
using ApexPost.Application.BranchManagement;
using ApexPost.Application.Catalogue;
using ApexPost.Application.Queries;
using ApexPost.Application.Events;
using ApexPost.Application.Inventory;
using ApexPost.Application.MoneyOrders;
using ApexPost.Application.Notifications;
using ApexPost.Application.Pricing;
using ApexPost.Application.Reports;
using ApexPost.Application.Repositories;
using ApexPost.Application.Shipping;
using ApexPost.Application.StaffManagement;
using ApexPost.Application.Transactions;
using ApexPost.Domain.ValueObjects;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.Queries;
using ApexPost.Infrastructure.Persistence.StoredProcedures;
using ApexPost.Infrastructure.Pricing;
using ApexPost.Infrastructure.Repositories;
using ApexPost.Infrastructure.Seed;
using ApexPost.Infrastructure.Auditing;
using ApexPost.Infrastructure.Security;
using ApexPost.Infrastructure.Simulation;
using ApexPost.Web.Services;
using ApexPost.Web.Security;
using ApexPost.Web.Filters;
using ApexPost.Application.Auditing;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Threading.RateLimiting;
using ApexPost.Web.Middleware;
using ApexPost.Observability.Logging;
using ApexPost.Observability.Telemetry;

var builder = WebApplication.CreateBuilder(args);
// Serilog (OBSERVABILITY.md): levels and sinks from the Serilog section of the configuration; enrichers, the
// correlation ID and the masking of passwords, keys and personal data in code. Staff are identified by their staff
// code, never by name or email.
builder.AddApexPostLogging("ApexPost.Web", new LogUserProperties(ApexPostClaimTypes.StaffId, "StaffId"));
// Week 6, S6: OpenTelemetry traces and metrics (OBSERVABILITY.md §7), exported over OTLP only when
// Telemetry:OtlpEndpoint is set (the "http-telemetry" launch profile does).
builder.AddApexPostTelemetry("ApexPost.Web");
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<AuditResourceFilter>();
    options.Filters.AddService<ValidationActionFilter>();
    options.Filters.AddService<PerformanceActionFilter>();
});
builder.Services.Configure<ActionPerformanceOptions>(builder.Configuration.GetSection("ApexPost:Performance"));
builder.Services.AddProblemDetails();
builder.Services.Configure<MaintenanceOptions>(builder.Configuration.GetSection("ApexPost:Maintenance"));
builder.Services.Configure<IntegrationSecurityOptions>(builder.Configuration.GetSection("ApexPost:Security:Integration"));
var approvedPartnerOrigin = builder.Configuration["ApexPost:Security:PartnerTrackingWidgetOrigin"];
builder.Services.AddCors(options => options.AddPolicy("PartnerTrackingWidget", policy =>
{
    if (Uri.TryCreate(approvedPartnerOrigin, UriKind.Absolute, out _)) policy.WithOrigins(approvedPartnerOrigin!).AllowAnyHeader().WithMethods("GET");
}));
var loginPermitLimit = builder.Configuration.GetValue<int?>("ApexPost:RateLimiting:LoginPermitLimit") ?? 5;
var integrationPermitLimit = builder.Configuration.GetValue<int?>("ApexPost:RateLimiting:IntegrationPermitLimit") ?? 60;
var integrationFailedKeyPermitLimit = builder.Configuration.GetValue<int?>("ApexPost:RateLimiting:IntegrationFailedKeyPermitLimit") ?? 10;
static FixedWindowRateLimiterOptions PerMinute(int permitLimit) =>
    new() { PermitLimit = Math.Max(1, permitLimit), Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true };
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Rate limiting runs before authentication, so a rejected request is anonymous; the policy name is the reason.
    options.OnRejected = (context, _) => new ValueTask(SecurityEventRecorder.RecordAsync(context.HttpContext, ApexPost.Application.Auditing.SecurityEventType.RateLimited, StatusCodes.Status429TooManyRequests,
        $"Rate limit '{context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? "unknown"}' exceeded"));
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => PerMinute(loginPermitLimit)));
    // One budget per verified partner (identified by its key, never by a header it chooses). A missing or wrong key
    // gets a small budget per client IP instead, so guessing keys is limited and never spends a partner's budget.
    options.AddPolicy("partner-integration", context =>
    {
        var partner = IntegrationPartner.Resolve(context, context.RequestServices.GetRequiredService<IOptionsMonitor<IntegrationSecurityOptions>>().CurrentValue);
        return partner is not null
            ? RateLimitPartition.GetFixedWindowLimiter(partner, _ => PerMinute(integrationPermitLimit))
            : RateLimitPartition.GetFixedWindowLimiter("unverified:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"), _ => PerMinute(integrationFailedKeyPermitLimit));
    });
});
// Outside Development the sign-in and antiforgery cookies are only ever sent over HTTPS, even if a request arrives
// over plain HTTP before the HTTPS redirect. Development keeps SameAsRequest so tests and http://localhost work.
var cookieSecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
// SuppressXFrameOptionsHeader: antiforgery would add "X-Frame-Options: SAMEORIGIN" to every page with a form, and
// SecurityHeadersMiddleware only adds its stricter DENY where no value is set yet, so form pages were SAMEORIGIN (SF-20).
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.SuppressXFrameOptionsHeader = true;
});
// No "Server: Kestrel" header, which names the server software to an attacker (SF-19).
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "ApexPost.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = cookieSecurePolicy;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = StaffCookieValidator.ValidateAsync;
        options.Events.OnRedirectToAccessDenied = AccessDeniedResponder.RespondAsync;
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthorizationPolicies.BranchManagerOnly, policy => policy.RequireRole("BranchManager"))
    .AddPolicy(AuthorizationPolicies.SameBranchOnly, policy => policy.RequireAuthenticatedUser().AddRequirements(new SameBranchRequirement()));
builder.Services.AddSingleton<IAuthorizationHandler, SameBranchAuthorizationHandler>();

// Local runtime folder for the data-protection key ring only; business data and the audit trail are in SQL Server.
var configuredDataDirectory = builder.Configuration["ApexPost:DataDirectory"] ?? "App_Data";
var dataDirectory = Path.IsPathRooted(configuredDataDirectory) ? configuredDataDirectory : Path.Combine(builder.Environment.ContentRootPath, configuredDataDirectory);
// The keys sign the sign-in cookie and the antiforgery tokens: whoever can read them can forge a session. On Windows
// they are encrypted at rest with DPAPI for the account the app runs as. On other systems the folder must be
// protected by its permissions; a production host there would add a certificate or a key vault (SECURITY-FINDINGS.md).
var dataProtection = builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "data-protection-keys")));
if (OperatingSystem.IsWindows()) dataProtection.ProtectKeysWithDpapi();

// SQL Server is the system of record. The connection string comes from user-secrets in Development
// (dotnet user-secrets set "ConnectionStrings:ApexPostDb" "...") and from deployment configuration elsewhere.
var connectionString = builder.Configuration.GetConnectionString(ApexPostDesignTimeDbContextFactory.ConnectionStringName)
    ?? throw new InvalidOperationException("ConnectionStrings:ApexPostDb is not configured. In Development set it with dotnet user-secrets; see README.md.");
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentStaffContext, HttpCurrentStaffContext>();
builder.Services.AddScoped<ICorrelationContext, HttpCorrelationContext>();
builder.Services.AddSingleton<AuditTrailLogger>();
builder.Services.AddScoped<AuditColumnsInterceptor>();
builder.Services.AddScoped<DataChangeAuditInterceptor>();
// One DbContext per request, shared by every repository and the unit of work of that request. The data-change
// audit runs first and records what changed; the audit-column stamps that follow are not part of the history.
builder.Services.AddDbContext<ApexPostDbContext>((services, options) => options
    .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
    .AddInterceptors(services.GetRequiredService<DataChangeAuditInterceptor>(), services.GetRequiredService<AuditColumnsInterceptor>()));
// Short-lived contexts for read-only work that runs in parallel (the reports page, ADR 0021). They never write, so
// they need no audit interceptor, and the request's scoped context above is never shared between threads.
builder.Services.AddSingleton<IDbContextFactory<ApexPostDbContext>>(services => new PooledDbContextFactory<ApexPostDbContext>(
    new DbContextOptionsBuilder<ApexPostDbContext>()
        .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
        .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
        .UseLoggerFactory(services.GetRequiredService<ILoggerFactory>())
        .Options));
builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
builder.Services.AddScoped<IBranchRepository, EfBranchRepository>();
builder.Services.AddScoped<ICounterRepository, EfCounterRepository>();
builder.Services.AddScoped<IStaffMemberRepository, EfStaffMemberRepository>();
builder.Services.AddScoped<IProductRepository, EfProductRepository>();
builder.Services.AddScoped<IInventoryRepository, EfInventoryRepository>();
builder.Services.AddScoped<IShipmentRepository, EfShipmentRepository>();
builder.Services.AddScoped<IMoneyOrderRepository, EfMoneyOrderRepository>();
builder.Services.AddScoped<ICounterTransactionRepository, EfCounterTransactionRepository>();
builder.Services.AddSingleton<ShippingRateCache>();
builder.Services.AddScoped<IShippingRateProvider, EfShippingRateProvider>();
builder.Services.AddScoped<DemoDataSeeder>();
// Scoped so audit rows share the request's options (and CreatedBy stamping), but each append opens its own context.
builder.Services.AddScoped<IAuditStore, EfAuditStore>();
builder.Services.AddScoped<ISecurityEventStore, EfSecurityEventStore>();
builder.Services.AddScoped<IAuditLogQueries, EfAuditLogQueries>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddScoped<SecurityEventRecorder>();
builder.Services.AddScoped<AuditResourceFilter>();
builder.Services.AddScoped<ValidationActionFilter>();
builder.Services.AddScoped<PerformanceActionFilter>();
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddScoped<LocalStaffAuthenticator>();
builder.Services.AddHostedService<DemoDataSeedHostedService>();

// The one place the low-stock threshold is read: stock alerts, the dashboard, the reports and the catalogue all use this singleton.
var inventoryThreshold = builder.Configuration.GetValue<int?>("ApexPost:Inventory:LowStockThreshold") ?? 10;
var notificationRecipient = builder.Configuration["ApexPost:Inventory:LowStockRecipient"] ?? "operations-alerts@example.test";
var highValueThreshold = builder.Configuration.GetValue<decimal?>("ApexPost:MoneyOrders:HighValueThreshold") ?? 1000m;
var moneyOrderFlatFee = builder.Configuration.GetValue<decimal?>("ApexPost:MoneyOrders:FlatFee") ?? 2.50m;
var moneyOrderFeeRate = builder.Configuration.GetValue<decimal?>("ApexPost:MoneyOrders:FeeRate") ?? 0.01m;
var taxRate = builder.Configuration.GetValue<decimal?>("ApexPost:Transactions:TaxRate") ?? 0m;
var courierLookupTimeout = builder.Configuration.GetValue<int?>("ApexPost:Courier:LookupTimeoutMilliseconds") ?? 2000;
builder.Services.AddSingleton<INotificationSender, LoggingNotificationSender>();
builder.Services.AddSingleton(new NotificationRecipients { Inventory = notificationRecipient });
builder.Services.AddSingleton<IEventObserver, NotificationEventObserver>();
builder.Services.AddSingleton<IEventPublisher, EventPublisher>();
builder.Services.AddSingleton(new InventoryServiceOptions { LowStockThreshold = inventoryThreshold });
builder.Services.AddSingleton<IMoneyOrderPolicy>(new MoneyOrderPolicy(new Money(highValueThreshold), MoneyOrderPolicy.FlatPlusPercentageFee(new Money(moneyOrderFlatFee), moneyOrderFeeRate)));
builder.Services.AddSingleton<ITaxPolicy>(new FixedRateTaxPolicy(taxRate));
builder.Services.AddSingleton<IIdentityVerifier, SimulatedIdentityVerifier>();
builder.Services.AddSingleton(builder.Configuration.GetSection("ApexPost:Courier").Get<SimulatedCourierOptions>() ?? new SimulatedCourierOptions());
builder.Services.AddSingleton<ICourierTrackingClient, SimulatedCourierTrackingClient>();
builder.Services.AddSingleton(new CourierTrackingOptions { LookupTimeout = TimeSpan.FromMilliseconds(Math.Max(1, courierLookupTimeout)) });
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<ShippingWorkflowService>();
builder.Services.AddScoped<ParcelStatusService>();
builder.Services.AddScoped<MoneyOrderWorkflowService>();
builder.Services.AddScoped<CounterTransactionWorkflowService>();
builder.Services.AddScoped<IBranchReportQueries, EfBranchReportQueries>();
builder.Services.AddScoped<IBranchReportPageQueries, ParallelBranchReportPageQueries>();
builder.Services.AddScoped<IBranchQueries, EfBranchQueries>();
builder.Services.AddScoped<ICatalogueQueries, EfCatalogueQueries>();
builder.Services.AddScoped<ITransactionQueries, EfTransactionQueries>();
builder.Services.AddScoped<IStaffQueries, EfStaffQueries>();
builder.Services.AddScoped<IShippingQueries, EfShippingQueries>();
builder.Services.AddScoped<IMoneyOrderQueries, EfMoneyOrderQueries>();
// The two writes that bypass SaveChanges keep their single statement / procedure call; the audited decorators add
// their DataChanges history in the same transaction.
builder.Services.AddScoped<EfCatalogueBulkUpdates>();
builder.Services.AddScoped<ICatalogueBulkUpdates, AuditedCatalogueBulkUpdates>();
builder.Services.AddScoped<PriceRevisionService>();
builder.Services.AddScoped<EfStockAdjustments>();
builder.Services.AddScoped<IStockAdjustments, AuditedStockAdjustments>();
builder.Services.AddScoped<StockAdjustmentService>();
builder.Services.AddScoped<StaffManagementService>();
builder.Services.AddScoped<BranchManagementService>();
builder.Services.AddScoped<ReferenceDataLookup>();

var app = builder.Build();
// First: the correlation ID, then one structured event per request (replaces the Week 3 RequestLoggingMiddleware).
app.UseApexPostRequestLogging();
app.UseMiddleware<ProblemDetailsExceptionMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection();
app.UseRouting();
app.UseMiddleware<MaintenanceModeMiddleware>();
app.UseCors();
// The limiter comes before the key check: it partitions by the verified partner, and a wrong key spends only its
// caller's small per-IP budget, so key guessing gets 429 (ADR 0004).
app.UseRateLimiter();
app.UseMiddleware<IntegrationApiKeyMiddleware>();
app.UseMiddleware<IpAllowlistMiddleware>();
app.UseAuthentication();
app.UseApexPostLogUser();
app.UseAuthorization();
app.MapStaticAssets();
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" })).AllowAnonymous();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();
await app.RunAsync();

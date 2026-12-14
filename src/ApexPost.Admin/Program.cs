using System.Security.Claims;
using ApexPost.Admin.Components;
using ApexPost.Admin.Security;
using ApexPost.Observability.Logging;
using ApexPost.Observability.Telemetry;

var builder = WebApplication.CreateBuilder(args);
// The same structured logging and masking as the API and the Web app (OBSERVABILITY.md). The admin is logged by the
// account's user name, never by the token, which no log property reads.
builder.AddApexPostLogging("ApexPost.Admin", new LogUserProperties(ClaimTypes.Name, "AdminUserName"));
// Traces and metrics (OBSERVABILITY.md §7); the API calls carry traceparent, so a page's trace continues in the API.
builder.AddApexPostTelemetry("ApexPost.Admin");

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
// Cookie sign-in holding the API's token, deny by default, and the "session expired" flow (AdminAuthentication).
builder.Services.AddAdminAuthentication();
// The typed client generated from contracts/v2.json, with the admin's token on every request (ApexPostApi:BaseAddress).
builder.Services.AddAdminApiClient(builder.Configuration);
builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
// No "Server: Kestrel" header, which names the server software to an attacker (SF-19).
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var app = builder.Build();
app.UseApexPostRequestLogging();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
// No page of the panel may be framed, sniffed, or leak its URL to another site. The content security policy lets a
// page load scripts, styles and images from the panel itself only, and talk to the panel only (its circuit's
// WebSocket included): an injected script or style, or a form posting elsewhere, is refused by the browser (SF-21).
app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers.ContentSecurityPolicy = AdminContentSecurityPolicy.Value;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    return next(context);
});
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseApexPostLogUser();
app.UseAuthorization();
app.UseAntiforgery();

// The stylesheet and script files are public; every page needs a signed-in admin unless it says otherwise.
app.MapStaticAssets().AllowAnonymous();
app.MapAdminSignOut();
app.MapRazorComponents<App>()
    // The frame-ancestors rule is in the panel's own policy above, so Blazor does not add a second, looser one.
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null);

await app.RunAsync();

/// <summary>The entry point, visible to the tests' WebApplicationFactory.</summary>
public partial class Program;

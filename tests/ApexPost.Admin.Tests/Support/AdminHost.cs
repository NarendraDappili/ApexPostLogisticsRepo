using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.Admin.Tests.Support;

/// <summary>
/// The admin panel in memory, with the API replaced by <see cref="StubApi"/> behind the real generated client and
/// bearer handler, a clock the test moves, keys that live only in memory, and a sink that sees every log event.
/// Clients talk to it over https://localhost, because the session cookie is Secure (__Host- prefix).
/// </summary>
internal sealed class AdminHost : WebApplicationFactory<Program>
{
    public ManualClock Clock { get; } = new();

    public StubApi Api { get; }

    public TestLogSink Logs { get; } = new();

    public AdminHost() => Api = new StubApi(Clock);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        // Program.cs reads the API's address before Build(), which only UseSetting reaches. Nothing listens there:
        // every request goes to the stub's handler.
        builder.UseSetting("ApexPostApi:BaseAddress", "https://api.apexpost.test/");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<Serilog.Core.ILogEventSink>(Logs);
            services.AddSingleton<TimeProvider>(Clock);
            services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options => options.TimeProvider = Clock);
            // Without this the suite would write a key ring into the user profile.
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(Api.CreateHandler));
        });
    }

    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost/"),
        AllowAutoRedirect = false,
        HandleCookies = true,
    });
}

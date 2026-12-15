using System.Security.Claims;
using ApexPost.Admin.Security;
using ApexPost.Client;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace ApexPost.Admin.Tests.Support;

/// <summary>
/// A bUnit context for the panel's pages: a strict mock of the API client (a call nobody set up fails the test), an
/// admin signed in, and bUnit's stand-ins for script calls, antiforgery and navigation.
/// </summary>
public abstract class AdminPageContext : BunitContext
{
    protected static readonly DateTimeOffset SessionEnds = new(2026, 12, 14, 15, 30, 0, TimeSpan.Zero);

    protected AdminPageContext()
    {
        // FocusOnNavigate and QuickGrid call scripts; bUnit answers them with defaults.
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(invocation => true);
        Services.AddSingleton(Api.Object);
        Services.AddSingleton<AntiforgeryStateProvider>(new TestAntiforgery());
        // What a prerender passes on to the interactive render (AdminPage.ReadApiOnceAsync); empty unless a test fills it.
        PrerenderedAnswers = this.AddBunitPersistentComponentState();
    }

    protected Mock<IApexPostClient> Api { get; } = new(MockBehavior.Strict);

    protected BunitPersistentComponentState PrerenderedAnswers { get; }

    protected BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    protected void SignInAdmin()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("back.office.test");
        authorization.SetRoles(AdminClaims.AdminRole);
        authorization.SetClaims(new Claim(AdminClaims.ExpiresClaim, SessionEnds.ToString("O", System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>The last place a page sent the browser, relative to the site, and whether it was a full page load.</summary>
    protected (string Uri, bool ForceLoad) LastVisit()
    {
        var visit = Navigation.History.First();
        return ("/" + Navigation.ToBaseRelativePath(Navigation.ToAbsoluteUri(visit.Uri).AbsoluteUri), visit.Options.ForceLoad);
    }

    private sealed class TestAntiforgery : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => new("test-antiforgery-token", "__RequestVerificationToken");
    }
}

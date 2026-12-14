using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.VulnerableDemo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Web.Controllers;

// =====================================================================================================================
// VULNERABLE DEMO, FIXED. Week 6, A2, branch week6-vuln-demo only. This branch is never merged.
// GET /VulnerableDemo/ProductSearch?term=... runs DemoProductSearch (SF-D1, SQL injection) and shows the term on the
// page (SF-D2, reflected XSS). Both were vulnerable in the previous commit and are fixed in this one. See
// SECURITY-FINDINGS.md on week6-security-admin.
// =====================================================================================================================

[Authorize]
public sealed class VulnerableDemoController(ApexPostDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> ProductSearch(string? term, CancellationToken cancellationToken)
    {
        term ??= string.Empty;
        var matches = await new DemoProductSearch(db).SearchAsync(term, cancellationToken);
        return View(new DemoProductSearchViewModel(term, matches));
    }
}

public sealed record DemoProductSearchViewModel(string Term, IReadOnlyList<DemoProductMatch> Matches);

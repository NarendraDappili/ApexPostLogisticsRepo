using ApexPost.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Infrastructure.VulnerableDemo;

// =====================================================================================================================
// VULNERABLE DEMO. Week 6, A2, branch week6-vuln-demo only. This branch is never merged.
// SECURITY-FINDINGS.md SF-D1: SQL injection. The search term is concatenated into the SQL text, so a quote in it ends
// the string literal and the rest runs as SQL: ' OR 1=1 -- returns every product, and a UNION reads other tables.
// =====================================================================================================================

/// <summary>Finds products whose name contains a term. DELIBERATELY VULNERABLE: see the banner above.</summary>
public sealed class DemoProductSearch(ApexPostDbContext db)
{
    public Task<List<DemoProductMatch>> SearchAsync(string term, CancellationToken cancellationToken) =>
        db.Database.SqlQueryRaw<DemoProductMatch>(
                "SELECT ProductCode, Name, UnitPrice FROM dbo.Products WHERE Name LIKE '%" + term + "%'")
            .ToListAsync(cancellationToken);
}

public sealed class DemoProductMatch
{
    public string ProductCode { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal UnitPrice { get; init; }
}

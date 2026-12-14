using ApexPost.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Infrastructure.VulnerableDemo;

// =====================================================================================================================
// VULNERABLE DEMO, FIXED. Week 6, A2, branch week6-vuln-demo only. This branch is never merged.
// SECURITY-FINDINGS.md SF-D1: SQL injection. The previous commit concatenated the search term into the SQL text.
// Fix: SqlQuery with an interpolated string, which EF Core sends as a parameter (@p0), so the term is only ever a value.
// The LIKE wildcards in the term (% _ [) are escaped too, so a term matches literally.
// =====================================================================================================================

/// <summary>Finds products whose name contains a term, with the term sent as a SQL parameter.</summary>
public sealed class DemoProductSearch(ApexPostDbContext db)
{
    public Task<List<DemoProductMatch>> SearchAsync(string term, CancellationToken cancellationToken)
    {
        var pattern = "%" + EscapeLikeWildcards(term) + "%";
        return db.Database.SqlQuery<DemoProductMatch>(
                $"SELECT ProductCode, Name, UnitPrice FROM dbo.Products WHERE Name LIKE {pattern} ESCAPE '\\'")
            .ToListAsync(cancellationToken);
    }

    private static string EscapeLikeWildcards(string term) =>
        term.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal);
}

public sealed class DemoProductMatch
{
    public string ProductCode { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal UnitPrice { get; init; }
}

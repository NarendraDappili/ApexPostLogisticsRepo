using System.Text.RegularExpressions;

namespace ApexPost.Web.IntegrationTests;

// =====================================================================================================================
// VULNERABLE DEMO. Week 6, A2, branch week6-vuln-demo only. This branch is never merged.
// These tests state what a safe product search must do. They fail on the vulnerable commit (SF-D1, SF-D2) and pass on
// the fix commit after it.
// =====================================================================================================================

/// <summary>The demo product search at /VulnerableDemo/ProductSearch, end to end against SQL Server.</summary>
public sealed class VulnerableDemoTests
{
    private const string SearchPath = "/VulnerableDemo/ProductSearch?term=";

    [Fact]
    public async Task The_search_finds_a_product_by_part_of_its_name()
    {
        var page = await SearchAsync("Envelope");

        Assert.Contains("<td>PRD-001</td>", page, StringComparison.Ordinal);
    }

    // SF-D1: a quote in the term must stay part of the value. If it ends the SQL string literal, the first payload
    // matches every product and the others read the staff table, password hashes included, through a UNION.
    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("x' UNION SELECT StaffCode, Name, 0 FROM dbo.Staff --")]
    [InlineData("x' UNION SELECT StaffCode, PasswordHash, 0 FROM dbo.Staff --")]
    public async Task An_injected_quote_in_the_term_matches_nothing_and_reads_no_other_table(string payload)
    {
        var page = await SearchAsync(payload);

        Assert.DoesNotContain("<td>PRD-001</td>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<td>STF-ADMIN-01</td>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("PBKDF2-SHA256$", page, StringComparison.Ordinal);
    }

    // The fix also escapes LIKE's wildcards, so a term is matched literally: % on its own is not every product.
    [Fact]
    public async Task A_wildcard_in_the_term_is_matched_literally()
    {
        var page = await SearchAsync("%");

        Assert.DoesNotContain("<td>PRD-001</td>", page, StringComparison.Ordinal);
    }

    // SF-D2: the term is shown back on the page, and must be shown as text.
    [Fact]
    public async Task A_script_in_the_term_is_shown_as_text()
    {
        var page = await SearchAsync("<img src=x onerror=alert(1)>");

        Assert.DoesNotContain("<img src=x", page, StringComparison.Ordinal);
        Assert.Contains("Results for &lt;img src=x onerror=alert(1)&gt;", page, StringComparison.Ordinal);
    }

    private static async Task<string> SearchAsync(string term)
    {
        await using var factory = new AuthWebApplicationFactory();
        await factory.SeedAsync();
        using var clerk = factory.CreateClient();
        var token = Regex.Match(await clerk.GetStringAsync("/Account/Login"), "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        using var signedIn = await clerk.PostAsync("/Account/Login", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("StaffId", "STF-CLERK-01"), new("Password", AuthWebApplicationFactory.TestPassword) ]));
        Assert.Equal(System.Net.HttpStatusCode.Redirect, signedIn.StatusCode);

        using var response = await clerk.GetAsync(SearchPath + Uri.EscapeDataString(term));
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }
}

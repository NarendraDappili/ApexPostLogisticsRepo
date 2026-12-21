namespace ApexPost.Branch.Models;

/// <summary>
/// The cities with an ApexPost branch, offered by the Branch picker of the shipment form. The API has no branch and
/// no list of branches (MAUI-DESIGN.md section 11), so the list is kept here, in one place. Picking a branch only
/// fills in the City field: any other city can still be typed, and the API checks the city as before.
/// </summary>
public static class BranchCities
{
    public static IReadOnlyList<string> All { get; } = new[] { "Bengaluru", "Chennai", "Delhi", "Hyderabad", "Kochi", "Kolkata", "Mumbai", "Pune" };

    /// <summary>The branch of this city, whatever its case and spaces, or null when the city has no branch.</summary>
    public static string? Of(string? city) =>
        All.FirstOrDefault(branch => string.Equals(branch, city?.Trim(), StringComparison.OrdinalIgnoreCase));
}

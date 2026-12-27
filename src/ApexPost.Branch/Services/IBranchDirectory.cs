using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>The ApexPost branches. The API has no list of them, so it comes with the app.</summary>
public interface IBranchDirectory
{
    Task<IReadOnlyList<BranchOffice>> GetAsync();
}

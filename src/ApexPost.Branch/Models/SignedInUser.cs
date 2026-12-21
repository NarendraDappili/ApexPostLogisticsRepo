namespace ApexPost.Branch.Models;

/// <summary>Who is signed in. The token itself stays inside the data service and is never given to a ViewModel.</summary>
public sealed record SignedInUser(string UserName, DateTimeOffset ExpiresAtUtc);

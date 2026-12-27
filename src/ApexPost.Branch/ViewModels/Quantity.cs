namespace ApexPost.Branch.ViewModels;

/// <summary>A number with its noun: "1 parcel", "3 parcels".</summary>
public static class Quantity
{
    public static string Of(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}

namespace ApexPost.Domain.Enums;

/// <summary>The state of a parcel when a branch counter received it; the same four as in the Branch app.</summary>
public enum ParcelCondition
{
    Good,
    Damaged,
    Wet,
    Opened
}

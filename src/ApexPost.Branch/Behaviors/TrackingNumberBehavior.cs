using ApexPost.Branch.Models;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// An Entry for a tracking number: upper case, only APX- followed by eight digits, and invalid until all of it is there.
/// </summary>
public sealed class TrackingNumberBehavior : EntryRuleBehavior
{
    protected override string Clean(string text) => TrackingNumbers.Clean(text);

    protected override bool Matches(string text) => TrackingNumbers.IsComplete(text);
}

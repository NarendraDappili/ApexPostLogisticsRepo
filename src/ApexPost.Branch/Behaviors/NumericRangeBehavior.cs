using System.Globalization;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// An Entry for a number: invalid when the text is no number, or outside <see cref="Minimum"/> to <see cref="Maximum"/>.
/// Like the form itself it understands both 2.5 and 2,5.
/// </summary>
public sealed class NumericRangeBehavior : EntryRuleBehavior
{
    public double Minimum { get; set; } = double.MinValue;

    public double Maximum { get; set; } = double.MaxValue;

    /// <summary>For something that is counted: 2.5 is then invalid too.</summary>
    public bool IsWholeNumber { get; set; }

    protected override bool Matches(string text) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
        && number >= Minimum
        && number <= Maximum
        && (!IsWholeNumber || double.IsInteger(number));
}

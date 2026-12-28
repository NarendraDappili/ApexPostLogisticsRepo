namespace ApexPost.Branch.Models;

public sealed record ConditionCount(ParcelCondition Condition, int Count);

/// <summary>The parcels received on one day, in the order they came in, and what the summary says about them.</summary>
public sealed class DayReport(DateOnly day, IReadOnlyList<Intake> intakes)
{
    public DateOnly Day { get; } = day;

    public IReadOnlyList<Intake> Intakes { get; } = intakes;

    /// <summary>Every condition, also one that no parcel had.</summary>
    public IReadOnlyList<ConditionCount> Conditions { get; } =
        Enum.GetValues<ParcelCondition>().Select(condition => new ConditionCount(condition, intakes.Count(intake => intake.Condition == condition))).ToList();

    public int WithPhoto => Intakes.Count(intake => intake.PhotoFile is not null);

    public int WithLocation => Intakes.Count(intake => intake.Position is not null);
}

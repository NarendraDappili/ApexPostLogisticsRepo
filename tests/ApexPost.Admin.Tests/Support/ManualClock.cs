namespace ApexPost.Admin.Tests.Support;

/// <summary>A clock the test moves, so a one-hour session can expire without waiting an hour.</summary>
internal sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

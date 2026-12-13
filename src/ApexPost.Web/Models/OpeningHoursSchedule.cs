using System.Globalization;
using System.Text.RegularExpressions;

namespace ApexPost.Web.Models;

/// <summary>
/// Opening times picked on the branch form, for weekdays, Saturday and Sunday, and the opening-hours text the branch
/// stores ("Mon-Fri 08:30-17:30; Sat 09:00-12:30"). Days with the same times are written together ("Mon-Sat 08:00-20:00"),
/// as in the seeded branches. The text stays the branch's single source; this only builds and reads it.
/// </summary>
public sealed partial record OpeningHoursSchedule(OpeningTimes? Weekdays, OpeningTimes? Saturday, OpeningTimes? Sunday)
{
    public bool IsEmpty => Weekdays is null && Saturday is null && Sunday is null;

    /// <summary>The stored text, for example "Mon-Fri 09:00-17:30; Sat 09:00-12:30".</summary>
    public string ToText() => string.Join("; ", Groups().Select(group => $"{group.Days} {group.Times}"));

    // Saturday with weekday hours joins the weekdays (Mon-Sat, or Mon-Sun if Sunday has them too); otherwise the
    // weekend days are written on their own, together if they share their hours.
    private IEnumerable<(string Days, OpeningTimes Times)> Groups()
    {
        if (Weekdays is not null && Weekdays == Saturday)
        {
            yield return (Weekdays == Sunday ? "Mon-Sun" : "Mon-Sat", Weekdays);
            if (Sunday is not null && Sunday != Weekdays) yield return ("Sun", Sunday);
            yield break;
        }

        if (Weekdays is not null) yield return ("Mon-Fri", Weekdays);
        if (Saturday is not null && Saturday == Sunday)
        {
            yield return ("Sat-Sun", Saturday);
            yield break;
        }

        if (Saturday is not null) yield return ("Sat", Saturday);
        if (Sunday is not null) yield return ("Sun", Sunday);
    }

    /// <summary>Reads text in the format <see cref="ToText"/> writes, or returns null for any other text.</summary>
    public static OpeningHoursSchedule? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        OpeningTimes? weekdays = null, saturday = null, sunday = null;
        foreach (var segment in text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (ParseSegment(segment) is not { } group) return null;
            var (days, times) = group;
            if (days.StartsWith("Mon", StringComparison.Ordinal) && !Assign(ref weekdays, times)) return null;
            if (days is "Mon-Sat" or "Mon-Sun" or "Sat" or "Sat-Sun" && !Assign(ref saturday, times)) return null;
            if (days is "Mon-Sun" or "Sun" or "Sat-Sun" && !Assign(ref sunday, times)) return null;
        }
        return new OpeningHoursSchedule(weekdays, saturday, sunday);
    }

    // One "<days> HH:mm-HH:mm" group, or null if it does not match or closes before it opens.
    private static (string Days, OpeningTimes Times)? ParseSegment(string segment)
    {
        var match = SegmentPattern().Match(segment);
        if (!match.Success || !TryParseTime(match.Groups["opens"].Value, out var opens) || !TryParseTime(match.Groups["closes"].Value, out var closes) || closes <= opens) return null;
        return (match.Groups["days"].Value, new OpeningTimes(opens, closes));
    }

    private static bool TryParseTime(string text, out TimeOnly time) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    // A day group given twice ("Sat 09:00-12:00; Sat 13:00-16:00") is not a format this schedule can show.
    private static bool Assign(ref OpeningTimes? slot, OpeningTimes times)
    {
        if (slot is not null) return false;
        slot = times;
        return true;
    }

    [GeneratedRegex(@"^(?<days>Mon-Fri|Mon-Sat|Mon-Sun|Sat-Sun|Sat|Sun) (?<opens>\d{2}:\d{2})-(?<closes>\d{2}:\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex SegmentPattern();
}

/// <summary>When a branch opens and closes on a day; it closes after it opens, on the same day.</summary>
public sealed record OpeningTimes(TimeOnly Opens, TimeOnly Closes)
{
    public override string ToString() =>
        $"{Opens.ToString("HH:mm", CultureInfo.InvariantCulture)}-{Closes.ToString("HH:mm", CultureInfo.InvariantCulture)}";
}

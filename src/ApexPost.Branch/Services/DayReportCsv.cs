using System.Globalization;
using System.Text;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The day report as a CSV file. No value can contain a comma or a quotation mark: they are numbers, times, words of the
/// app and tracking numbers the back end has confirmed. The notes, which people type, are not in the report.
/// </summary>
public static class DayReportCsv
{
    private const string Header = "Time,Tracking number,Condition,Latitude,Longitude,Accuracy (m),Photo";

    public static string FileName(DayReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return string.Create(CultureInfo.InvariantCulture, $"ApexPost-day-report-{report.Day:yyyy-MM-dd}.csv");
    }

    public static byte[] Write(DayReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var text = new StringBuilder(Header).Append("\r\n");
        foreach (var intake in report.Intakes)
        {
            text.Append(CultureInfo.InvariantCulture, $"{intake.ReceivedAtUtc.LocalDateTime:yyyy-MM-dd HH:mm:ss},{intake.TrackingNumber},{intake.Condition},")
                .Append(CultureInfo.InvariantCulture, $"{intake.Position?.Latitude:F6},{intake.Position?.Longitude:F6},{intake.Position?.AccuracyMeters:F0},")
                .Append(intake.PhotoFile is null ? "no" : "yes")
                .Append("\r\n");
        }

        // Excel recognises UTF-8 only by this mark at the start.
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.ToString())];
    }
}

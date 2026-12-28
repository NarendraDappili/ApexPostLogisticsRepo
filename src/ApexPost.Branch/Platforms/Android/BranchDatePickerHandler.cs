using Android.App;
using Android.Content;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace ApexPost.Branch.Handlers;

/// <summary>
/// The calendar in the colours of the app's theme. On its own it takes the activity's: white text on the app's amber,
/// and a mix of both themes when the app is dark and the device is not. A mapper cannot change this, because the handler
/// makes the dialog only when it opens.
/// </summary>
internal sealed class BranchDatePickerHandler : DatePickerHandler
{
    protected override DatePickerDialog CreateDatePickerDialog(int year, int month, int day)
    {
        var isDark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
        var calendar = new DatePickerDialog(
            Context,
            isDark ? Resource.Style.CalendarDark : Resource.Style.CalendarLight,
            (_, chosen) => VirtualView?.Date = chosen.Date,
            year,
            month,
            day);
        // The buttons do not follow the accent of the dialog, and they exist only once it is shown.
        calendar.ShowEvent += (_, _) =>
        {
            var color = HandlerCustomisations.ThemeColor("Primary").ToPlatform();
            calendar.GetButton((int)DialogButtonType.Positive)?.SetTextColor(color);
            calendar.GetButton((int)DialogButtonType.Negative)?.SetTextColor(color);
        };
        return calendar;
    }
}

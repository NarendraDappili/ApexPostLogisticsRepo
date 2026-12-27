using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The parcels this device received on one day: a summary first, and the export as a CSV file. It is today's report, and
/// an earlier day can be chosen, for a counter that closes late or forgot yesterday's.
/// </summary>
public sealed partial class DayReportViewModel(IShipmentDataService data, INavigationService navigation, IIntakeStore intakes, IFileSaver files)
    : ViewModelBase(data, navigation)
{
    public DateTime Today { get; } = DateTime.Today;

    /// <summary>A DateTime, because the date picker works with one. Its time is not used.</summary>
    [ObservableProperty]
    public partial DateTime? Day { get; set; } = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIntakes))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial DayReport? Report { get; private set; }

    public bool HasIntakes => Report?.Intakes.Count > 0;

    /// <summary>Whether and under which name the file was saved, or null.</summary>
    [ObservableProperty]
    public partial string? SavedMessage { get; private set; }

    [RelayCommand]
    private Task LoadAsync() => GuardAsync(async () =>
    {
        var day = DateOnly.FromDateTime(Day ?? Today);
        Report = new DayReport(day, await intakes.GetAsync(day));
    });

    [RelayCommand(CanExecute = nameof(HasIntakes))]
    private Task ExportAsync(CancellationToken cancellationToken) => GuardAsync(async () =>
    {
        SavedMessage = null;
        if (Report is not { } report) return;
        using var file = new MemoryStream(DayReportCsv.Write(report));
        var result = await files.SaveAsync(DayReportCsv.FileName(report), file, cancellationToken);
        // The Toolkit reports a closed dialog and a real failure alike, and this is true for both.
        SavedMessage = result.IsSuccessful ? $"Saved as {Path.GetFileName(result.FilePath)}." : "The report was not saved.";
    });

    partial void OnDayChanged(DateTime? value)
    {
        SavedMessage = null;
        LoadCommand.Execute(null);
    }
}

using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Many shipments from one CSV file: choose it, see which rows are valid, and create those one after another. The API has
/// no call for many shipments, so each row is a call of its own and gets its own result.
/// </summary>
public sealed partial class CsvImportViewModel(IShipmentDataService data, INavigationService navigation, ICsvFilePicker files)
    : ViewModelBase(data, navigation)
{
    // The rows that passed the app's checks, in the order of the file.
    private List<ImportRow> _valid = [];

    public string Columns => ShipmentCsv.Header;

    public string Limit => $"Up to {ShipmentCsv.MaxRows} rows. The first line names the columns:";

    [ObservableProperty]
    public partial string? FileName { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ImportGroup> Groups { get; private set; } = [];

    /// <summary>Decision D5: whether the import goes on after a row that the back end refused. The user can change it.</summary>
    [ObservableProperty]
    public partial bool ContinuesOnError { get; set; } = true;

    [ObservableProperty]
    public partial bool IsImporting { get; private set; }

    /// <summary>How the last import ended, or null.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    public bool HasRows => _valid.Count > 0;

    public int Total => _valid.Count;

    public int Created => Count(ImportState.Created);

    public int Refused => Count(ImportState.Refused);

    /// <summary>The rows that failed the app's checks. They stand below the others, so their number is shown at the top.</summary>
    [ObservableProperty]
    public partial int Invalid { get; private set; }

    /// <summary>From 0 to 1: how many of the valid rows have a result.</summary>
    public double Progress => HasRows ? (Created + Refused) / (double)Total : 0;

    public string ImportText => Count(ImportState.Ready) is > 0 and var ready ? $"Import {Quantity.Of(ready, "row")}" : "Import";

    protected override IRelayCommand[] WaitingCommands => [PickFileCommand, ImportCommand, ShowShipmentsCommand];

    private bool CanImport => IsIdle && Count(ImportState.Ready) > 0;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task PickFileAsync() => GuardAsync(async () =>
    {
        if (await files.PickAsync() is not { } picked) return;

        ClearErrors();
        Notice = null;
        FileName = picked.Name;
        var file = ShipmentCsv.Read(picked.Content);
        ErrorMessage = file.Problem;

        var rows = file.Rows.Select(row => new ImportRow(row)).ToLookup(row => row.State == ImportState.Ready);
        _valid = [.. rows[true]];
        Invalid = rows[false].Count();
        Groups = new[] { new ImportGroup("Can be imported", rows[true]), new ImportGroup("Cannot be imported", rows[false]) }.Where(group => group.Count > 0).ToList();
        ShowProgress();
    });

    /// <summary>
    /// Sends the rows that are still ready. Cancel stops it between two rows: a call that is already on its way is
    /// finished, because otherwise nobody would know whether its shipment was created.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanImport), AllowConcurrentExecutions = false, IncludeCancelCommand = true)]
    private Task ImportAsync(CancellationToken cancellationToken) => RunAsync(async () =>
    {
        Notice = null;
        IsImporting = true;
        try
        {
            await SendAsync(cancellationToken);
        }
        finally
        {
            // Only after an error in the app itself: a row is never left as if it were still on its way.
            _valid.Find(row => row.State == ImportState.Sending)?.Become(ImportState.Ready);
            IsImporting = false;
            ShowProgress();
        }
    });

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ShowShipmentsAsync() => NavigateAsync(() =>
        Navigation.GoToAsync(Routes.Absolute(Routes.Shipments).With(RouteParameters.Status, RouteParameters.AllStatuses)));

    private async Task SendAsync(CancellationToken cancellationToken)
    {
        foreach (var row in _valid.Where(row => row.State == ImportState.Ready).ToList())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                Notice = $"Import cancelled. {Left()}";
                return;
            }

            row.Become(ImportState.Sending);
            try
            {
                await Data.CreateShipmentAsync(row.Row.TrackingNumber, row.Row.Details!);
                row.Become(ImportState.Created);
            }
            catch (DataServiceException failure) when (failure.Error is DataServiceError.Unreachable or DataServiceError.SessionExpired)
            {
                // Every other row would fail in the same way, so the import stops, and this row can be sent again.
                row.Become(ImportState.Ready);
                Notice = $"Import stopped at line {row.Row.Line}. {Left()}";
                throw;
            }
            catch (DataServiceException failure)
            {
                row.Become(ImportState.Refused, UserMessages.ForRow(failure));
                if (!ContinuesOnError)
                {
                    Notice = $"Import stopped at line {row.Row.Line}. {Left()}";
                    return;
                }
            }

            ShowProgress();
        }

        Notice = "Import finished.";
    }

    private string Left() => Count(ImportState.Ready) switch
    {
        0 => "No rows are left.",
        1 => "1 row is left.",
        var ready => $"{ready} rows are left.",
    };

    private int Count(ImportState state) => _valid.Count(row => row.State == state);

    private void ShowProgress()
    {
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(Created));
        OnPropertyChanged(nameof(Refused));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(ImportText));
        ImportCommand.NotifyCanExecuteChanged();
    }
}

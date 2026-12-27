using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One shipment and its scan history. It starts with the shipment the list already had, so the page is never empty, and
/// reads both again from the back end each time it appears.
/// </summary>
public sealed partial class ShipmentDetailsViewModel : ViewModelBase
{
    private readonly Func<Shipment, Task> _openEdit;

    /// <param name="data">The back end.</param>
    /// <param name="shipment">The shipment the user chose.</param>
    /// <param name="openEdit">Opens the edit form of the shipment as it is now.</param>
    public ShipmentDetailsViewModel(IShipmentDataService data, Shipment shipment, Func<Shipment, Task> openEdit)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(shipment);
        ArgumentNullException.ThrowIfNull(openEdit);
        _openEdit = openEdit;
        Shipment = shipment;
    }

    [ObservableProperty]
    public partial Shipment Shipment { get; private set; }

    /// <summary>The scans, oldest first, as the back end returns them.</summary>
    public ObservableCollection<Scan> Scans { get; } = [];

    /// <summary>Which of the page's two views is shown: the scan history, or the overview.</summary>
    [ObservableProperty]
    public partial bool IsHistoryShown { get; private set; }

    /// <summary>What an empty history says, once it is known to be empty.</summary>
    [ObservableProperty]
    public partial string EmptyMessage { get; private set; } = string.Empty;

    protected override IRelayCommand[] WaitingCommands => [LoadCommand, EditCommand];

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LoadAsync() => RunAsync(ReadAsync);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task EditAsync() => NavigateAsync(() => _openEdit(Shipment));

    [RelayCommand]
    private void ShowOverview() => IsHistoryShown = false;

    [RelayCommand]
    private void ShowHistory() => IsHistoryShown = true;

    private async Task ReadAsync()
    {
        Shipment = await Data.GetShipmentAsync(Shipment.TrackingNumber);
        var scans = await Data.GetScansAsync(Shipment.TrackingNumber);
        Scans.Clear();
        foreach (var scan in scans) Scans.Add(scan);
        EmptyMessage = "No scans yet. The first one is made when a courier picks the parcel up.";
    }
}

using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One shipment and its scan history. It starts with the shipment the list already had, so the page is never empty, and
/// reads both again from the back end each time it appears.
/// </summary>
public sealed class ShipmentDetailsViewModel : ViewModelBase
{
    private Shipment _shipment;
    private bool _isHistoryShown;
    private string _emptyMessage = string.Empty;

    /// <param name="data">The back end.</param>
    /// <param name="shipment">The shipment the user chose.</param>
    /// <param name="openEdit">Opens the edit form of the shipment as it is now.</param>
    public ShipmentDetailsViewModel(IShipmentDataService data, Shipment shipment, Func<Shipment, Task> openEdit)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(shipment);
        ArgumentNullException.ThrowIfNull(openEdit);
        _shipment = shipment;
        LoadCommand = CreateCommand(LoadAsync);
        EditCommand = CreateNavigationCommand(() => openEdit(Shipment));
        ShowOverviewCommand = new RelayCommand(() => IsHistoryShown = false);
        ShowHistoryCommand = new RelayCommand(() => IsHistoryShown = true);
    }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand EditCommand { get; }

    public RelayCommand ShowOverviewCommand { get; }

    public RelayCommand ShowHistoryCommand { get; }

    public Shipment Shipment
    {
        get => _shipment;
        private set => SetProperty(ref _shipment, value);
    }

    /// <summary>The scans, oldest first, as the back end returns them.</summary>
    public ObservableCollection<Scan> Scans { get; } = [];

    /// <summary>Which of the page's two views is shown: the scan history, or the overview.</summary>
    public bool IsHistoryShown
    {
        get => _isHistoryShown;
        private set => SetProperty(ref _isHistoryShown, value);
    }

    /// <summary>What an empty history says, once it is known to be empty.</summary>
    public string EmptyMessage
    {
        get => _emptyMessage;
        private set => SetProperty(ref _emptyMessage, value);
    }

    private async Task LoadAsync()
    {
        Shipment = await Data.GetShipmentAsync(Shipment.TrackingNumber);
        var scans = await Data.GetScansAsync(Shipment.TrackingNumber);
        Scans.Clear();
        foreach (var scan in scans) Scans.Add(scan);
        EmptyMessage = "No scans yet. The first one is made when a courier picks the parcel up.";
    }
}

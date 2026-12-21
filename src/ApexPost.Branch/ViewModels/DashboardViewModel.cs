using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The dashboard: the totals from the back end, read again each time the page appears, and the quick actions.</summary>
public sealed class DashboardViewModel : ViewModelBase
{
    private ShipmentTotals? _totals;

    /// <param name="data">The back end.</param>
    /// <param name="openShipments">Opens the list, with a status to filter by or null for all.</param>
    /// <param name="openNewShipment">Opens the form for a new shipment.</param>
    /// <param name="openSettings">Opens the settings.</param>
    public DashboardViewModel(IShipmentDataService data, Func<ShipmentStatus?, Task> openShipments, Func<Task> openNewShipment, Func<Task> openSettings)
        : base(data)
    {
        ArgumentNullException.ThrowIfNull(openShipments);
        ArgumentNullException.ThrowIfNull(openNewShipment);
        ArgumentNullException.ThrowIfNull(openSettings);
        LoadCommand = CreateCommand(LoadAsync);
        // Moving to another page is not a call to the back end, so it works while the totals are still loading.
        OpenShipmentsCommand = CreateMoveCommand(status => openShipments(status as ShipmentStatus?));
        NewShipmentCommand = CreateMoveCommand(_ => openNewShipment());
        SettingsCommand = CreateMoveCommand(_ => openSettings());
    }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand OpenShipmentsCommand { get; }

    public AsyncRelayCommand NewShipmentCommand { get; }

    public AsyncRelayCommand SettingsCommand { get; }

    public string Greeting => $"Hello, {Data.User?.UserName}";

    /// <summary>The numbers, or null until the first answer. A failed refresh keeps the last known ones.</summary>
    public ShipmentTotals? Totals
    {
        get => _totals;
        private set => SetProperty(ref _totals, value);
    }

    private async Task LoadAsync() => Totals = await Data.GetTotalsAsync();
}

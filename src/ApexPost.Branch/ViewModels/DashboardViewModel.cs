using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>The dashboard: the totals from the back end, read again each time the page appears, and the quick actions.</summary>
public sealed partial class DashboardViewModel : ViewModelBase
{
    private readonly Func<ShipmentStatus?, Task> _openShipments;
    private readonly Func<Task> _openNewShipment;
    private readonly Func<Task> _openSettings;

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
        _openShipments = openShipments;
        _openNewShipment = openNewShipment;
        _openSettings = openSettings;
    }

    public string Greeting => $"Hello, {Data.User?.UserName}";

    /// <summary>The numbers, or null until the first answer. A failed refresh keeps the last known ones.</summary>
    [ObservableProperty]
    public partial ShipmentTotals? Totals { get; private set; }

    protected override IRelayCommand[] WaitingCommands => [LoadCommand];

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LoadAsync() => RunAsync(async () => Totals = await Data.GetTotalsAsync());

    // Moving to another page is not a call to the back end, so these three work while the totals are still loading.
    [RelayCommand]
    private Task OpenShipmentsAsync(ShipmentStatus? status) => NavigateAsync(() => _openShipments(status));

    [RelayCommand]
    private Task NewShipmentAsync() => NavigateAsync(_openNewShipment);

    [RelayCommand]
    private Task SettingsAsync() => NavigateAsync(_openSettings);
}

using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One shipment and its scan history. The route brings only the tracking number, and the page reads the shipment from
/// the back end each time it appears, so it opens the same way from the list, the scanner and the new shipment form.
/// </summary>
public sealed partial class ShipmentDetailsViewModel(IShipmentDataService data, INavigationService navigation, IIntakeStore intakes)
    : ViewModelBase(data, navigation), IQueryAttributable
{
    [ObservableProperty]
    public partial string TrackingNumber { get; private set; } = string.Empty;

    /// <summary>The shipment, or null until the first answer.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShipment))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand), nameof(ShowLabelCommand), nameof(ReceiveCommand))]
    public partial Shipment? Shipment { get; private set; }

    public bool HasShipment => Shipment is not null;

    /// <summary>The scans, oldest first, as the back end returns them.</summary>
    public ObservableCollection<Scan> Scans { get; } = [];

    /// <summary>When this counter received the parcel, the latest first. They are kept on this device only.</summary>
    public ObservableCollection<Intake> Intakes { get; } = [];

    [ObservableProperty]
    public partial bool HasIntakes { get; private set; }

    /// <summary>Which of the page's two views is shown: the scan history, or the overview.</summary>
    [ObservableProperty]
    public partial bool IsHistoryShown { get; private set; }

    /// <summary>What an empty history says, once it is known to be empty.</summary>
    [ObservableProperty]
    public partial string EmptyMessage { get; private set; } = string.Empty;

    protected override IRelayCommand[] WaitingCommands => [LoadCommand, EditCommand, ShowLabelCommand, ReceiveCommand];

    private bool CanUseShipment => IsIdle && HasShipment;

    /// <summary>Shell calls this again with the same number when the user comes back from the edit form.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.Text(RouteParameters.TrackingNumber) is { } trackingNumber) TrackingNumber = trackingNumber;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task LoadAsync() => RunAsync(ReadAsync);

    // The whole shipment goes with the route: it was read a moment ago, so the form opens filled in.
    [RelayCommand(CanExecute = nameof(CanUseShipment))]
    private Task EditAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.ShipmentEdit, RouteParameters.Shipment, Shipment!));

    // Only the number: the label page reads the shipment itself, so a label never shows an old city or weight.
    [RelayCommand(CanExecute = nameof(CanUseShipment))]
    private Task ShowLabelAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.Label.With(RouteParameters.TrackingNumber, TrackingNumber)));

    [RelayCommand(CanExecute = nameof(CanUseShipment))]
    private Task ReceiveAsync() => NavigateAsync(() => Navigation.GoToAsync(Routes.Intake.With(RouteParameters.TrackingNumber, TrackingNumber)));

    [RelayCommand]
    private void ShowOverview() => IsHistoryShown = false;

    [RelayCommand]
    private void ShowHistory() => IsHistoryShown = true;

    private async Task ReadAsync()
    {
        // First, because this needs no server: the intake shows even when the shipment cannot be read.
        var received = await intakes.GetAsync(TrackingNumber);
        Intakes.Clear();
        foreach (var intake in received) Intakes.Add(intake);
        HasIntakes = Intakes.Count > 0;

        Shipment = await Data.GetShipmentAsync(TrackingNumber);
        var scans = await Data.GetScansAsync(TrackingNumber);
        Scans.Clear();
        foreach (var scan in scans) Scans.Add(scan);
        EmptyMessage = "No scans yet. The first one is made when a courier picks the parcel up.";
    }
}

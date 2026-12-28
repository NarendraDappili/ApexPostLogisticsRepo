using ApexPost.Branch.Models;
using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The form for an existing shipment: its details, its status, and Delete. The app offers every change and shows the
/// API's answer, because only the API knows which role and which status allow it.
/// </summary>
public sealed partial class EditShipmentViewModel(IShipmentDataService data, INavigationService navigation)
    : ShipmentFormViewModel(data, navigation), IQueryAttributable
{
    // The shipment as the back end has it, to see what the user changed. It arrives with the route, before the page shows.
    private Shipment? _shipment;

    [ObservableProperty]
    public partial string TrackingNumber { get; private set; } = string.Empty;

    public IReadOnlyList<ShipmentStatus> Statuses { get; } = Enum.GetValues<ShipmentStatus>();

    [ObservableProperty]
    public partial ShipmentStatus Status { get; set; }

    /// <summary>Says that the details were saved when the status change after them was refused.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    protected override IRelayCommand[] WaitingCommands => [.. base.WaitingCommands, DeleteCommand];

    protected override bool IsFilled => base.IsFilled && _shipment is not null;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!query.TryGetValue(RouteParameters.Shipment, out var value) || value is not Shipment shipment) return;
        _shipment = shipment;
        TrackingNumber = shipment.TrackingNumber;
        Status = shipment.Status;
        Fill(shipment);
    }

    protected override Task CloseAsync() => Navigation.LeaveAsync(Routes.ShipmentEdit);

    /// <summary>
    /// The API has one endpoint for the details and one for the status. Each is called only if something changed. The
    /// details go first, because a shipment that becomes Delivered or Failed can no longer be edited.
    /// </summary>
    protected override async Task SaveShipmentAsync()
    {
        if (_shipment is null) return;
        var details = ReadDetails();
        if (details != DetailsOf(_shipment))
        {
            _shipment = await Data.UpdateShipmentAsync(TrackingNumber, details);
            Notice = "The details were saved. The status was not changed.";
        }

        if (Status != _shipment.Status) _shipment = await Data.ChangeStatusAsync(TrackingNumber, Status);
        Notice = null;
        await CloseAsync();
    }

    protected override void ClearErrors()
    {
        base.ClearErrors();
        Notice = null;
    }

    // The question is not a call to the back end, so IsBusy starts only after the user has said yes.
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task DeleteAsync() => NavigateAsync(async () =>
    {
        if (await Navigation.ConfirmAsync("Delete shipment", $"Delete {TrackingNumber}? This cannot be undone.", "Delete", "Keep"))
        {
            await RunAsync(DeleteShipmentAsync);
        }
    });

    private async Task DeleteShipmentAsync()
    {
        await Data.DeleteShipmentAsync(TrackingNumber);
        // Two pages back: the details behind this form show a shipment that no longer exists.
        await Navigation.LeaveAsync(Routes.ShipmentEdit, $"{Routes.Back}/{Routes.Back}");
    }

    private static ShipmentDetails DetailsOf(Shipment shipment) =>
        new(shipment.RecipientName, shipment.RecipientPhone, shipment.RecipientAddress, shipment.City, shipment.WeightKg);
}

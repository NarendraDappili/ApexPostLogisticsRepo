using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The form for an existing shipment: its details, its status, and Delete. The app offers every change and shows the
/// API's answer, because only the API knows which role and which status allow it.
/// </summary>
public sealed partial class EditShipmentViewModel : ShipmentFormViewModel
{
    private readonly Func<Task> _close;
    private readonly Func<Task> _deleted;
    private readonly Func<string, Task<bool>> _confirmDelete;
    private Shipment _shipment;

    /// <param name="data">The back end.</param>
    /// <param name="shipment">The shipment to edit.</param>
    /// <param name="close">Goes back to the details, after saving or cancelling.</param>
    /// <param name="deleted">Goes back to the list, after deleting.</param>
    /// <param name="confirmDelete">Asks the user to confirm; true to delete.</param>
    public EditShipmentViewModel(IShipmentDataService data, Shipment shipment, Func<Task> close, Func<Task> deleted, Func<string, Task<bool>> confirmDelete)
        : base(data, close)
    {
        ArgumentNullException.ThrowIfNull(shipment);
        ArgumentNullException.ThrowIfNull(deleted);
        ArgumentNullException.ThrowIfNull(confirmDelete);
        _close = close;
        _deleted = deleted;
        _confirmDelete = confirmDelete;
        _shipment = shipment;
        Status = shipment.Status;
        Fill(shipment);
    }

    public string TrackingNumber => _shipment.TrackingNumber;

    public IReadOnlyList<ShipmentStatus> Statuses { get; } = Enum.GetValues<ShipmentStatus>();

    [ObservableProperty]
    public partial ShipmentStatus Status { get; set; }

    /// <summary>Says that the details were saved when the status change after them was refused.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    protected override IRelayCommand[] WaitingCommands => [.. base.WaitingCommands, DeleteCommand];

    /// <summary>
    /// The API has one endpoint for the details and one for the status. Each is called only if something changed. The
    /// details go first, because a shipment that becomes Delivered or Failed can no longer be edited.
    /// </summary>
    protected override async Task SaveShipmentAsync()
    {
        var details = ReadDetails();
        if (details != DetailsOf(_shipment))
        {
            _shipment = await Data.UpdateShipmentAsync(TrackingNumber, details);
            Notice = "The details were saved. The status was not changed.";
        }

        if (Status != _shipment.Status) _shipment = await Data.ChangeStatusAsync(TrackingNumber, Status);
        Notice = null;
        await _close();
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
        if (await _confirmDelete(TrackingNumber)) await RunAsync(DeleteShipmentAsync);
    });

    private async Task DeleteShipmentAsync()
    {
        await Data.DeleteShipmentAsync(TrackingNumber);
        await _deleted();
    }

    private static ShipmentDetails DetailsOf(Shipment shipment) =>
        new(shipment.RecipientName, shipment.RecipientPhone, shipment.RecipientAddress, shipment.City, shipment.WeightKg);
}

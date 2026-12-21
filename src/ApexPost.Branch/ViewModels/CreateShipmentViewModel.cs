using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The form for a new shipment. After it is saved, the form is empty again for the next one.</summary>
public sealed class CreateShipmentViewModel : ShipmentFormViewModel
{
    private readonly Func<Shipment, Task> _created;
    private string _trackingNumber = string.Empty;

    /// <param name="data">The back end.</param>
    /// <param name="created">Opens the list with the new shipment's details on top.</param>
    /// <param name="close">Leaves the form without saving.</param>
    public CreateShipmentViewModel(IShipmentDataService data, Func<Shipment, Task> created, Func<Task> close)
        : base(data, close)
    {
        ArgumentNullException.ThrowIfNull(created);
        _created = created;
    }

    public string TrackingNumber
    {
        get => _trackingNumber;
        set => SetField(ref _trackingNumber, value, ApiFields.TrackingNumber);
    }

    protected override bool IsFilled => base.IsFilled && !string.IsNullOrWhiteSpace(TrackingNumber);

    protected override async Task SaveAsync()
    {
        var shipment = await Data.CreateShipmentAsync(TrackingNumber.Trim().ToUpperInvariant(), ReadDetails());
        TrackingNumber = string.Empty;
        Fill(null);
        await _created(shipment);
    }
}

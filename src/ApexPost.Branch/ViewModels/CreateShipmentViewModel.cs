using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.ViewModels;

/// <summary>The form for a new shipment. After it is saved, the form is empty again for the next one.</summary>
public sealed partial class CreateShipmentViewModel : ShipmentFormViewModel
{
    private readonly Func<Shipment, Task> _created;

    /// <param name="data">The back end.</param>
    /// <param name="created">Opens the list with the new shipment's details on top.</param>
    /// <param name="close">Leaves the form without saving.</param>
    public CreateShipmentViewModel(IShipmentDataService data, Func<Shipment, Task> created, Func<Task> close)
        : base(data, close)
    {
        ArgumentNullException.ThrowIfNull(created);
        _created = created;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string TrackingNumber { get; set; } = string.Empty;

    protected override bool IsFilled => base.IsFilled && !string.IsNullOrWhiteSpace(TrackingNumber);

    partial void OnTrackingNumberChanged(string value) => ClearError(ApiFields.TrackingNumber);

    protected override async Task SaveShipmentAsync()
    {
        var shipment = await Data.CreateShipmentAsync(TrackingNumber.Trim().ToUpperInvariant(), ReadDetails());
        TrackingNumber = string.Empty;
        Fill(null);
        await _created(shipment);
    }
}

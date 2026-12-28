using ApexPost.Branch.Navigation;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Branch.ViewModels;

/// <summary>The form for a new shipment. After it is saved, the form is empty again for the next one.</summary>
public sealed partial class CreateShipmentViewModel(IShipmentDataService data, INavigationService navigation)
    : ShipmentFormViewModel(data, navigation), IQueryAttributable
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string TrackingNumber { get; set; } = string.Empty;

    protected override bool IsFilled => base.IsFilled && !string.IsNullOrWhiteSpace(TrackingNumber);

    /// <summary>A number the scanner did not find comes with the route: "//newshipment?trackingNumber=APX-12345678".</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.Text(RouteParameters.TrackingNumber) is { } trackingNumber) TrackingNumber = trackingNumber;
    }

    protected override Task CloseAsync() => Navigation.GoToAsync(Routes.Absolute(Routes.Shipments));

    partial void OnTrackingNumberChanged(string value) => ClearError(ApiFields.TrackingNumber);

    protected override async Task SaveShipmentAsync()
    {
        var shipment = await Data.CreateShipmentAsync(TrackingNumber.Trim().ToUpperInvariant(), ReadDetails());
        TrackingNumber = string.Empty;
        Fill(null);
        // The list first, with every status so that it contains the new shipment, and its details on top.
        await Navigation.GoToAsync(Routes.Absolute(Routes.Shipments).With(RouteParameters.Status, RouteParameters.AllStatuses));
        await Navigation.GoToAsync(Routes.ShipmentDetails.With(RouteParameters.TrackingNumber, shipment.TrackingNumber));
    }
}

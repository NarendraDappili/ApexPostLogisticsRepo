using ApexPost.Branch.Models;

namespace ApexPost.Branch.Controls;

/// <summary>The label of a parcel: a QR code and a Code 128 barcode of the tracking number, the city and the weight.</summary>
public partial class ShipmentLabel : ContentView
{
    public static readonly BindableProperty ShipmentProperty =
        BindableProperty.Create(nameof(Shipment), typeof(Shipment), typeof(ShipmentLabel));

    public static readonly BindableProperty TakePictureProperty =
        BindableProperty.Create(nameof(TakePicture), typeof(Func<Task<Stream?>>), typeof(ShipmentLabel), defaultBindingMode: BindingMode.OneWayToSource);

    public ShipmentLabel()
    {
        InitializeComponent();
        TakePicture = CaptureAsync;
    }

    public Shipment? Shipment
    {
        get => (Shipment?)GetValue(ShipmentProperty);
        set => SetValue(ShipmentProperty, value);
    }

    /// <summary>Given to the ViewModel, which can so save the label without knowing the control: a PNG of the label.</summary>
    public Func<Task<Stream?>>? TakePicture
    {
        get => (Func<Task<Stream?>>?)GetValue(TakePictureProperty);
        set => SetValue(TakePictureProperty, value);
    }

    private async Task<Stream?> CaptureAsync() =>
        await Paper.CaptureAsync() is { } picture ? await picture.OpenReadAsync() : null;
}

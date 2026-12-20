using ApexPost.Branch.Models;

namespace ApexPost.Branch.Controls;

/// <summary>A shipment's status as a coloured pill: <c>&lt;controls:StatusBadge Status="{Binding Status}" /&gt;</c>.</summary>
public partial class StatusBadge : ContentView
{
    public static readonly BindableProperty StatusProperty =
        BindableProperty.Create(nameof(Status), typeof(ShipmentStatus), typeof(StatusBadge), ShipmentStatus.Created);

    public StatusBadge()
    {
        InitializeComponent();
    }

    public ShipmentStatus Status
    {
        get => (ShipmentStatus)GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }
}

using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>A scan type as the status it stands for, so the scan history uses the same StatusBadge as the list.</summary>
public sealed class ScanTypeToStatusConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        ScanType.Pickup => ShipmentStatus.PickedUp,
        ScanType.InTransit => ShipmentStatus.InTransit,
        ScanType.Delivered => ShipmentStatus.Delivered,
        ScanType.Failed => ShipmentStatus.Failed,
        _ => ShipmentStatus.Created,
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("A scan is only shown, never changed.");
}

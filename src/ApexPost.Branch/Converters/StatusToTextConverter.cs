using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>A shipment status in words: OutForDelivery is shown as "Out for delivery". No status is shown as the ConverterParameter, for example "All".</summary>
public sealed class StatusToTextConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ShipmentStatus status ? TextOf(status) : parameter as string ?? string.Empty;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("The words are only shown, never turned back into a status.");

    public static string TextOf(ShipmentStatus status) => status switch
    {
        ShipmentStatus.PickedUp => "Picked up",
        ShipmentStatus.InTransit => "In transit",
        ShipmentStatus.OutForDelivery => "Out for delivery",
        _ => status.ToString(),
    };
}

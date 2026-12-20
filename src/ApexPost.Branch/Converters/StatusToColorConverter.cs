using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>A shipment status as its badge colour. The colours are the "Status…" resources in Colors.xaml.</summary>
public sealed class StatusToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ShipmentStatus status ? ColorOf(status) : Colors.Transparent;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("A colour is only shown, never turned back into a status.");

    public static Color ColorOf(ShipmentStatus status) =>
        Application.Current?.Resources.TryGetValue($"Status{status}", out var color) == true && color is Color found
            ? found
            : throw new InvalidOperationException($"Colors.xaml has no colour named Status{status}.");
}

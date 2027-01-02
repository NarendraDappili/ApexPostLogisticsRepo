using System.Globalization;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.Converters;

public sealed class StatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as string) switch
    {
        Delivery.Delivered => Color.FromArgb("#2E7D32"),
        "Failed" => Color.FromArgb("#C62828"),
        _ => Color.FromArgb("#F2A900"),
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

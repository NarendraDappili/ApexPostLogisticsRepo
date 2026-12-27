using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>Metres to a distance people read: "850 m", "2.4 km" or "1,204 km".</summary>
public sealed class DistanceToTextConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        // The limits lie where the rounded number would change its form, so there is no "1000 m" and no "100.0 km".
        double meters and < 999.5 => string.Create(culture, $"{meters:F0} m"),
        double meters and < 99_950 => string.Create(culture, $"{meters / 1000:F1} km"),
        double meters => string.Create(culture, $"{meters / 1000:N0} km"),
        _ => null,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

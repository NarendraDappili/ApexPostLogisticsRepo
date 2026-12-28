using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>A position to its coordinates: "18.5204° N, 73.8567° E". Four decimals are about 11 metres.</summary>
public sealed class PositionToTextConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is GeoPosition position
            ? string.Create(culture, $"{Math.Abs(position.Latitude):F4}° {(position.Latitude < 0 ? 'S' : 'N')}, {Math.Abs(position.Longitude):F4}° {(position.Longitude < 0 ? 'W' : 'E')}")
            : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

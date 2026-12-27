using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>How full a bag is, as a colour: amber when it is nearly full and red when it is. The colours are in Colors.xaml.</summary>
public sealed class BagCountToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is BagCount count
            ? Application.Current?.Resources[count.IsFull ? "BagFull" : count.IsNearlyFull ? "BagNearlyFull" : "BagOpen"]
            : Colors.Transparent;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

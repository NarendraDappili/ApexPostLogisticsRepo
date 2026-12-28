using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Converters;

/// <summary>The state of a CSV row → the colour of its badge. The colours are in Colors.xaml: "Import" and the state's name.</summary>
public sealed class ImportStateToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ImportState state ? Application.Current?.Resources[$"Import{state}"] : Colors.Transparent;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

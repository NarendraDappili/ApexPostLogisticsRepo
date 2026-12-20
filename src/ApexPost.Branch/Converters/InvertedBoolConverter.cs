using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>Turns true into false and back, for example to disable a form while IsBusy is true.</summary>
public sealed class InvertedBoolConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

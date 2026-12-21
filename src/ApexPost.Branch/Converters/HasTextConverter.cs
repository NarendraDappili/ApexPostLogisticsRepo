using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>True when there is text to show, so an empty message takes no space on the page.</summary>
public sealed class HasTextConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string text && !string.IsNullOrWhiteSpace(text);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("Visibility is only read from the text.");
}

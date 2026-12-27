using System.Globalization;

namespace ApexPost.Branch.Converters;

/// <summary>
/// The glyph of a menu item's icon. Shell types the icon as ImageSource, which has no Glyph, so a compiled binding
/// cannot read it by path. The menu shows the glyph in a Label, whose colour follows the theme.
/// </summary>
public sealed class IconToGlyphConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as FontImageSource)?.Glyph;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

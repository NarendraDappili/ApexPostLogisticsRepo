using System.Globalization;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.Converters;

/// <summary>The name of an intake's photo to its picture, or to a placeholder when there is none or it was cleared away.</summary>
public sealed class PhotoToImageConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string file && File.Exists(PhotoService.PathOf(file))
            ? ImageSource.FromFile(PhotoService.PathOf(file))
            : ImageSource.FromFile("no_photo.png");

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

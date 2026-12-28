using Windows.Foundation;
using Windows.Graphics.Imaging;

namespace ApexPost.Branch.Services;

public sealed partial class PhotoService
{
    private static async partial Task ShrinkAsync(string source, string target, int longestSide, int quality)
    {
        using var input = File.OpenRead(source).AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(input);
        var scale = Math.Min(1d, longestSide / (double)Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        var transform = new BitmapTransform
        {
            ScaledWidth = Math.Max(1, (uint)Math.Round(decoder.PixelWidth * scale)),
            ScaledHeight = Math.Max(1, (uint)Math.Round(decoder.PixelHeight * scale)),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        // The scale is applied first, then the picture is turned upright: a picture on its side swaps its sizes.
        var pixels = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
        var turned = decoder.OrientedPixelWidth != decoder.PixelWidth;

        using var output = File.Create(target).AsRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(
            BitmapEncoder.JpegEncoderId,
            output,
            new BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(quality / 100f, PropertyType.Single) });
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Ignore,
            turned ? transform.ScaledHeight : transform.ScaledWidth,
            turned ? transform.ScaledWidth : transform.ScaledHeight,
            96,
            96,
            pixels.DetachPixelData());
        await encoder.FlushAsync();
    }
}

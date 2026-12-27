using Android.Graphics;
using Android.Media;

namespace ApexPost.Branch.Services;

public sealed partial class PhotoService
{
    private static partial Task ShrinkAsync(string source, string target, int longestSide, int quality) => Task.Run(() =>
    {
        using var size = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeFile(source, size);

        // Half, a quarter and so on while reading: a full camera picture would take some 50 MB of memory.
        var sample = 1;
        while (Math.Max(size.OutWidth, size.OutHeight) / (sample * 2) >= longestSide) sample *= 2;
        using var options = new BitmapFactory.Options { InSampleSize = sample };
        using var picture = BitmapFactory.DecodeFile(source, options) ?? throw new IOException("The file is not a picture.");

        var scale = Math.Min(1f, longestSide / (float)Math.Max(picture.Width, picture.Height));
        using var matrix = new Matrix();
        matrix.PostScale(scale, scale);
        matrix.PostRotate(Rotation(source));
        using var result = Bitmap.CreateBitmap(picture, 0, 0, picture.Width, picture.Height, matrix, filter: true);
        using var file = File.Create(target);
        if (!result.Compress(Bitmap.CompressFormat.Jpeg!, quality, file)) throw new IOException("The photo could not be saved.");
    });

    // A phone saves the picture as its sensor lies and notes beside it how to turn it.
    private static float Rotation(string source)
    {
        using var exif = new ExifInterface(source);
        return (Orientation)exif.GetAttributeInt(ExifInterface.TagOrientation, (int)Orientation.Normal) switch
        {
            Orientation.Rotate90 => 90,
            Orientation.Rotate180 => 180,
            Orientation.Rotate270 => 270,
            _ => 0,
        };
    }
}

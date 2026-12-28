using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed partial class PhotoService : IPhotoService
{
    // Decision D2: large enough to read a handwritten label, small enough to keep many. The one place for both numbers.
    private const int LongestSide = 1600;
    private const int JpegQuality = 80;

    public static string Folder { get; } = Path.Combine(FileSystem.AppDataDirectory, "intake-photos");

    // On Windows the app is a plain program without a package, and most desktops have no camera that faces a parcel.
    public bool UsesCamera => OperatingSystem.IsAndroid() && MediaPicker.Default.IsCaptureSupported;

    public async Task<StoredPhoto?> AddAsync()
    {
        // Without options, MAUI gives the picture just as the camera made it, so its real size is known.
        var picked = UsesCamera
            ? await MediaPicker.Default.CapturePhotoAsync()
            : (await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions { SelectionLimit = 1 })).FirstOrDefault();
        if (picked is null) return null;

        var original = Path.Combine(FileSystem.CacheDirectory, $"{Guid.NewGuid():N}.original");
        try
        {
            await using (var from = await picked.OpenReadAsync())
            await using (var to = File.Create(original))
            {
                await from.CopyToAsync(to);
            }

            Directory.CreateDirectory(Folder);
            var file = $"{Guid.NewGuid():N}.jpg";
            await ShrinkAsync(original, PathOf(file), LongestSide, JpegQuality);
            return new StoredPhoto(file, new FileInfo(original).Length, new FileInfo(PathOf(file)).Length);
        }
        finally
        {
            File.Delete(original);
            // The camera's own copy is in the cache. A file the user chose is somewhere else and is left alone.
            if (UsesCamera && picked.FullPath.StartsWith(FileSystem.CacheDirectory, StringComparison.Ordinal)) File.Delete(picked.FullPath);
        }
    }

    public void Remove(string file) => File.Delete(PathOf(file));

    public void KeepOnly(IReadOnlySet<string> files)
    {
        if (!Directory.Exists(Folder)) return;
        foreach (var path in Directory.EnumerateFiles(Folder))
        {
            if (!files.Contains(Path.GetFileName(path))) File.Delete(path);
        }
    }

    public static string PathOf(string file) => Path.Combine(Folder, file);

    /// <summary>
    /// Saves a picture as JPEG, turned upright and no larger than asked. Only the pixels are kept, so what the camera
    /// wrote into the file, such as its own location, is not.
    /// </summary>
    private static partial Task ShrinkAsync(string source, string target, int longestSide, int quality);
}

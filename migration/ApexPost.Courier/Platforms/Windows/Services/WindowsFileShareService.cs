using ApexPost.Courier.Services;

namespace ApexPost.Courier.Platforms.Windows.Services;

public sealed class WindowsFileShareService(IShare share, IFileSystem files) : IFileShareService
{
    public async Task ShareTextFileAsync(string fileName, string content)
    {
        // Unlike on Android, the folder may not exist yet: the app runs without being installed.
        Directory.CreateDirectory(files.CacheDirectory);
        var path = Path.Combine(files.CacheDirectory, fileName);
        await File.WriteAllTextAsync(path, content);

        await share.RequestAsync(new ShareFileRequest("Share delivery summary", new ShareFile(path, "text/plain")));
    }
}

using ApexPost.Courier.Services;

namespace ApexPost.Courier.Platforms.Android.Services;

public sealed class AndroidFileShareService(IShare share, IFileSystem files) : IFileShareService
{
    public async Task ShareTextFileAsync(string fileName, string content)
    {
        var path = Path.Combine(files.CacheDirectory, fileName);
        await File.WriteAllTextAsync(path, content);

        await share.RequestAsync(new ShareFileRequest("Share delivery summary", new ShareFile(path, "text/plain")));
    }
}

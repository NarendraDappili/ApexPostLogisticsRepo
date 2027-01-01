using System.IO;
using System.Threading.Tasks;
using ApexPost.Courier.Droid.Services;
using ApexPost.Courier.Services;
using Xamarin.Essentials;

[assembly: Xamarin.Forms.Dependency(typeof(FileShareService))]

namespace ApexPost.Courier.Droid.Services
{
    public class FileShareService : IFileShareService
    {
        public async Task ShareTextFileAsync(string fileName, string content)
        {
            var path = Path.Combine(FileSystem.CacheDirectory, fileName);
            File.WriteAllText(path, content);

            await Share.RequestAsync(new ShareFileRequest
            {
                Title = "Share delivery summary",
                File = new ShareFile(path, "text/plain")
            });
        }
    }
}

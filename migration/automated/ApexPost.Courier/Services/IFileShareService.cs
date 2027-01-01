using System.Threading.Tasks;

namespace ApexPost.Courier.Services
{
    /// <summary>Saves a text file and opens the platform share sheet. Implemented in each platform project.</summary>
    public interface IFileShareService
    {
        Task ShareTextFileAsync(string fileName, string content);
    }
}

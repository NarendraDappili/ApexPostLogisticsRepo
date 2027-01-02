namespace ApexPost.Courier.Services;

/// <summary>Saves a text file and opens the platform's share sheet. Implemented for each platform.</summary>
public interface IFileShareService
{
    Task ShareTextFileAsync(string fileName, string content);
}

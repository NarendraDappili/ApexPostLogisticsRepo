namespace ApexPost.Branch.Services;

/// <summary>A file the user chose.</summary>
public sealed record PickedFile(string Name, byte[] Content);

/// <summary>Lets the user choose a CSV file. No permission is needed: the app may read only the file that is chosen.</summary>
public interface ICsvFilePicker
{
    /// <summary>The file, or null when the user chose none. Of a file that is too large, only the first part is read.</summary>
    Task<PickedFile?> PickAsync();
}

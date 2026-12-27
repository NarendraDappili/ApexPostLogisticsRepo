using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>The photos of received parcels, in the app's own folder on this device.</summary>
public interface IPhotoService
{
    /// <summary>Whether a photo is taken with the camera here. If not, <see cref="AddAsync"/> lets the user choose a file.</summary>
    bool UsesCamera { get; }

    /// <summary>A new photo, made smaller and saved; null when the user stopped.</summary>
    Task<StoredPhoto?> AddAsync();

    void Remove(string file);

    /// <summary>Deletes every photo that is not in the list.</summary>
    void KeepOnly(IReadOnlySet<string> files);
}

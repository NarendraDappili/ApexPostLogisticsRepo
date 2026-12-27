using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The bag that is being filled. There is one for the whole app, so the bag page and the scanner work on the same one,
/// and it is still there when the user has been elsewhere. It is not kept when the app closes.
/// </summary>
public interface IDispatchBagStore
{
    DispatchBag Open { get; }

    /// <summary>How many parcels a bag may hold: set in Settings and kept on the device.</summary>
    int Limit { get; set; }

    BagCount Count { get; }

    /// <summary>Closes the open bag and returns it. The next scan starts a new one.</summary>
    DispatchBag Close();
}

using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed class DispatchBagStore : IDispatchBagStore
{
    // Decision D7: the limit until the user sets one in Settings.
    private const int DefaultLimit = 20;
    private const string PreferenceKey = "bagLimit";

    public DispatchBag Open { get; private set; } = new();

    public int Limit
    {
        get => Preferences.Default.Get(PreferenceKey, DefaultLimit);
        set => Preferences.Default.Set(PreferenceKey, value);
    }

    public BagCount Count => new(Open.Items.Count, Limit);

    public DispatchBag Close()
    {
        var closed = Open;
        closed.Close();
        Open = new DispatchBag();
        return closed;
    }
}

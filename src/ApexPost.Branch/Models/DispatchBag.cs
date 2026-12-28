namespace ApexPost.Branch.Models;

/// <summary>One parcel in a dispatch bag, as its shipment was when it was scanned.</summary>
public sealed record BagItem(string TrackingNumber, string City, decimal WeightKg, DateTimeOffset ScannedAtUtc);

/// <summary>How many parcels are in the bag, and how many may be.</summary>
public sealed record BagCount(int Items, int Limit)
{
    public bool IsFull => Items >= Limit;

    /// <summary>One in five places left, or fewer.</summary>
    public bool IsNearlyFull => Items * 5 >= Limit * 4;

    public string Text => $"{Items} of {Limit}";
}

/// <summary>
/// The parcels that leave the branch together. It is filled scan by scan; once closed, the whole object goes to the
/// summary page.
/// </summary>
public sealed class DispatchBag
{
    private readonly List<BagItem> _items = [];

    public IReadOnlyList<BagItem> Items => _items;

    /// <summary>The first scan, whether it was accepted or not; null before that.</summary>
    public DateTimeOffset? StartedAtUtc { get; private set; }

    public DateTimeOffset? ClosedAtUtc { get; private set; }

    public int DuplicatesRejected { get; private set; }

    /// <summary>Numbers that the back end does not know.</summary>
    public int UnknownRejected { get; private set; }

    public decimal WeightKg => _items.Sum(item => item.WeightKg);

    public bool Contains(string trackingNumber) => _items.Exists(item => item.TrackingNumber == trackingNumber);

    public void Add(Shipment shipment)
    {
        ArgumentNullException.ThrowIfNull(shipment);
        Start();
        _items.Add(new BagItem(shipment.TrackingNumber, shipment.City, shipment.WeightKg, DateTimeOffset.UtcNow));
    }

    public void Remove(BagItem item) => _items.Remove(item);

    public void RejectDuplicate()
    {
        Start();
        DuplicatesRejected++;
    }

    public void RejectUnknown()
    {
        Start();
        UnknownRejected++;
    }

    public void Close() => ClosedAtUtc = DateTimeOffset.UtcNow;

    private void Start() => StartedAtUtc ??= DateTimeOffset.UtcNow;
}

/// <summary>The parcels of a bag that go to the same city: one group of the list.</summary>
public sealed class BagGroup(string city, IEnumerable<BagItem> items) : List<BagItem>(items)
{
    public string City { get; } = city;

    public decimal WeightKg => this.Sum(item => item.WeightKg);

    /// <summary>By city, and in each city the latest scan first.</summary>
    public static List<BagGroup> ByCity(DispatchBag bag)
    {
        ArgumentNullException.ThrowIfNull(bag);
        return bag.Items
            .GroupBy(item => item.City, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new BagGroup(group.Key, group.OrderByDescending(item => item.ScannedAtUtc)))
            .ToList();
    }
}

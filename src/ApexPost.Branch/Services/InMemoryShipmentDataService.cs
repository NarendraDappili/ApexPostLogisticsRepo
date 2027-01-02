using System.Globalization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The Week 7 stand-in for the API: fictional shipments in memory, so every screen can be built and tried without a
/// server. It copies the API's answers, refusals included, only as far as the screens need them. Nothing is saved.
/// Any user name and password sign in, except the password "wrong", which is refused.
/// </summary>
public sealed class InMemoryShipmentDataService(TimeSpan delay) : IShipmentDataService
{
    private const string RefusedPassword = "wrong";
    private readonly List<Shipment> _shipments = CreateShipments();

    public SignedInUser? User { get; private set; }

    // The sample session never ends, so nothing raises this.
    public event EventHandler? SessionExpired { add { } remove { } }

    public Task RestoreSessionAsync() => Task.CompletedTask;

    public async Task<SignedInUser> SignInAsync(string userName, string password)
    {
        await Task.Delay(delay);
        if (password == RefusedPassword) throw new DataServiceException(DataServiceError.SignInRefused, "The user name or password is incorrect.");
        return User = new SignedInUser(userName, DateTimeOffset.UtcNow.AddHours(1));
    }

    public void SignOut() => User = null;

    public async Task<ShipmentTotals> GetTotalsAsync()
    {
        await Task.Delay(delay);
        return new ShipmentTotals(Count(ShipmentStatus.Created), Count(ShipmentStatus.InTransit), Count(ShipmentStatus.Delivered), Count(ShipmentStatus.Failed));
    }

    public async Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query)
    {
        await Task.Delay(delay);
        var matches = _shipments
            .Where(shipment => query.Status is null || shipment.Status == query.Status)
            .Where(shipment => string.IsNullOrWhiteSpace(query.City) || shipment.City.Equals(query.City.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        var items = matches.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        return new ShipmentPage(items, query.Page, matches.Count, (int)Math.Ceiling(matches.Count / (double)query.PageSize));
    }

    public async Task<Shipment> GetShipmentAsync(string trackingNumber)
    {
        await Task.Delay(delay);
        return Find(trackingNumber);
    }

    public async Task<IReadOnlyList<Scan>> GetScansAsync(string trackingNumber)
    {
        await Task.Delay(delay);
        return CreateScans(Find(trackingNumber));
    }

    public async Task<Shipment> CreateShipmentAsync(string trackingNumber, ShipmentDetails details)
    {
        await Task.Delay(delay);
        var errors = Check(details);
        if (trackingNumber.Length != 12 || !trackingNumber.StartsWith("APX-", StringComparison.Ordinal) || !trackingNumber[4..].All(char.IsAsciiDigit))
        {
            errors[ApiFields.TrackingNumber] = "trackingNumber must be APX- followed by eight digits, for example APX-24000001.";
        }

        Refuse(errors);
        if (_shipments.Exists(shipment => shipment.TrackingNumber == trackingNumber))
        {
            throw new DataServiceException(DataServiceError.Conflict, $"A shipment with the tracking number {trackingNumber} already exists.");
        }

        var created = Apply(new Shipment(trackingNumber, ShipmentStatus.Created, 0, "", "", "", "", null), details);
        _shipments.Insert(0, created);
        return created;
    }

    public async Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDetails details)
    {
        await Task.Delay(delay);
        Refuse(Check(details));
        var current = Find(trackingNumber);
        if (current.Status is ShipmentStatus.Delivered or ShipmentStatus.Failed)
        {
            throw new DataServiceException(DataServiceError.Conflict, $"The shipment is {current.Status}; its details can no longer change.");
        }

        var updated = Apply(current, details);
        _shipments[_shipments.IndexOf(current)] = updated;
        return updated;
    }

    public async Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status)
    {
        await Task.Delay(delay);
        Find(trackingNumber);
        // The same answer as the API's: only a courier may change the status.
        throw new DataServiceException(DataServiceError.Forbidden);
    }

    public async Task DeleteShipmentAsync(string trackingNumber)
    {
        await Task.Delay(delay);
        var shipment = Find(trackingNumber);
        if (shipment.Status != ShipmentStatus.Created)
        {
            throw new DataServiceException(DataServiceError.Conflict, $"Shipment {trackingNumber} is {shipment.Status}; only a shipment that is still Created can be deleted.");
        }

        _shipments.Remove(shipment);
    }

    private int Count(ShipmentStatus status) => _shipments.Count(shipment => shipment.Status == status);

    private Shipment Find(string trackingNumber) =>
        _shipments.Find(shipment => shipment.TrackingNumber.Equals(trackingNumber, StringComparison.OrdinalIgnoreCase))
        ?? throw new DataServiceException(DataServiceError.NotFound, $"No shipment has the tracking number {trackingNumber}.");

    private static Shipment Apply(Shipment shipment, ShipmentDetails details) => shipment with
    {
        RecipientName = details.RecipientName,
        RecipientPhone = details.RecipientPhone,
        RecipientAddress = details.RecipientAddress,
        City = details.City,
        WeightKg = details.WeightKg,
    };

    private static Dictionary<string, string> Check(ShipmentDetails details)
    {
        var errors = new Dictionary<string, string>();
        if (details.RecipientPhone.Count(char.IsAsciiDigit) is < 7 or > 15)
        {
            errors[ApiFields.RecipientPhone] = "recipientPhone must have 7 to 15 digits and may contain only a leading +, spaces, hyphens and brackets.";
        }

        if (details.WeightKg is < 0.1m or > 70m) errors[ApiFields.WeightKg] = "weightKg must be between 0.1 and 70 kg.";
        return errors;
    }

    private static void Refuse(Dictionary<string, string> errors)
    {
        if (errors.Count > 0) throw new DataServiceException(DataServiceError.Invalid, fieldErrors: errors);
    }

    private static List<Shipment> CreateShipments()
    {
        (string Name, string Street, string City)[] recipients =
        [
            ("Asha Verma", "12 Lake View Road", "Hyderabad"),
            ("Daniel Brooks", "48 Station Street", "Pune"),
            ("Meera Nair", "7 Temple Lane", "Kochi"),
            ("Oliver Grant", "230 Harbour Road", "Mumbai"),
            ("Farah Khan", "91 Garden Avenue", "Bengaluru"),
            ("Rohan Desai", "16 Market Square", "Hyderabad"),
            ("Lucia Romano", "5 Hill Crescent", "Chennai"),
        ];
        var statuses = Enum.GetValues<ShipmentStatus>();

        return [.. Enumerable.Range(0, 34).Select(i =>
        {
            var (name, street, city) = recipients[i % recipients.Length];
            var shipment = new Shipment(
                string.Create(CultureInfo.InvariantCulture, $"APX-{24000001 + i}"),
                statuses[i % statuses.Length],
                0.4m + (i * 1.35m),
                name,
                string.Create(CultureInfo.InvariantCulture, $"+91 90000 {10000 + i}"),
                street,
                city,
                null);
            var last = CreateScans(shipment).LastOrDefault();
            return last is null ? shipment : shipment with { LatestScan = new LatestScan(last.Type, last.Location, last.ScannedAtUtc) };
        })];
    }

    /// <summary>A believable history for a shipment's status, oldest first, as the API returns it.</summary>
    private static List<Scan> CreateScans(Shipment shipment)
    {
        (ScanType Type, string Location, string? Notes)[] journey =
        [
            (ScanType.Pickup, "Collected at the branch counter", null),
            (ScanType.InTransit, "Regional sorting centre", "Arrived with the evening truck"),
            (ScanType.Delivered, shipment.City, "Handed to the recipient"),
        ];
        var taken = shipment.Status switch
        {
            ShipmentStatus.Created => 0,
            ShipmentStatus.PickedUp => 1,
            ShipmentStatus.InTransit or ShipmentStatus.OutForDelivery => 2,
            _ => 3,
        };
        var start = DateTimeOffset.UtcNow.Date.AddDays(-2).AddHours(9);

        return [.. journey.Take(taken)
            .Select((step, i) => new Scan(
                $"scan::{shipment.TrackingNumber}-{i}",
                i == 2 && shipment.Status == ShipmentStatus.Failed ? ScanType.Failed : step.Type,
                step.Location,
                "courier-07",
                new DateTimeOffset(start.AddHours(i * 20), TimeSpan.Zero),
                i == 2 && shipment.Status == ShipmentStatus.Failed ? "Nobody at the address after three attempts" : step.Notes))];
    }
}

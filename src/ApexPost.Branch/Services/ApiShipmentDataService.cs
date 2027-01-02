using ApexPost.Branch.Models;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// The ApexPost API behind <see cref="IShipmentDataService"/>, through the Week 4 typed client. It signs in, gives the
/// token to <see cref="ITokenStorageService"/> and keeps no copy, and translates: the API's contracts to the app's models, and its refusals to
/// <see cref="DataServiceException"/>. It holds no shipments and checks no rules.
/// </summary>
public sealed class ApiShipmentDataService : IShipmentDataService
{
    private readonly IApexPostClient _api;
    private readonly ITokenStorageService _tokens;

    /// <param name="address">The root of the API, ending with a slash.</param>
    public ApiShipmentDataService(Uri address, ITokenStorageService tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        _tokens = tokens;
        // One HttpClient for as long as the app runs, so it is never disposed. The default time-out of 100 seconds is
        // too long to leave someone at a counter waiting; 30 is enough for a server that has only just started.
        _api = new ApexPostClient(new HttpClient(new AuthTokenHandler(tokens) { InnerHandler = new HttpClientHandler() })
        {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(30),
        });
    }

    public event EventHandler? SessionExpired;

    public SignedInUser? User { get; private set; }

    public async Task RestoreSessionAsync()
    {
        if (await _tokens.ReadAsync() is { } session) User = new SignedInUser(session.UserName, session.ExpiresAtUtc);
    }

    public async Task<SignedInUser> SignInAsync(string userName, string password)
    {
        // The last session ends here, also when this sign-in is refused.
        SignOut();
        try
        {
            var token = await _api.CreateAccessTokenAsync(new TokenRequest { UserName = userName, Password = password });
            await _tokens.SaveAsync(new StoredSession(token.AccessToken, userName, token.ExpiresAtUtc));
            return User = new SignedInUser(userName, token.ExpiresAtUtc);
        }
        catch (Exception exception) when (ApiErrors.From(exception) is { } failure)
        {
            // A 401 here is a wrong password, not a session that ended.
            throw failure.Error == DataServiceError.SessionExpired ? new DataServiceException(DataServiceError.SignInRefused, failure.Detail, innerException: exception) : failure;
        }
    }

    public void SignOut()
    {
        User = null;
        _tokens.Clear();
    }

    /// <summary>The API has no summary endpoint, so each number is the total of a list of one shipment, asked for together.</summary>
    public Task<ShipmentTotals> GetTotalsAsync() => CallAsync(async () =>
    {
        var totals = await Task.WhenAll(CountAsync(TrackingStatus.Created), CountAsync(TrackingStatus.InTransit), CountAsync(TrackingStatus.Delivered), CountAsync(TrackingStatus.Failed));
        return new ShipmentTotals(totals[0], totals[1], totals[2], totals[3]);
    });

    public Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return CallAsync(async () =>
        {
            var page = await _api.ListShipmentsAsync(query.Page, query.PageSize, ToApi(query.Status), query.City);
            return new ShipmentPage(page.Items.Select(ToModel).ToList(), page.Page, page.TotalCount, page.TotalPages);
        });
    }

    public Task<Shipment> GetShipmentAsync(string trackingNumber) =>
        CallAsync(async () => ToModel(await _api.GetShipmentAsync(trackingNumber)));

    public Task<IReadOnlyList<Scan>> GetScansAsync(string trackingNumber) => CallAsync<IReadOnlyList<Scan>>(async () =>
    {
        var scans = await _api.GetScanHistoryAsync(trackingNumber);
        return scans.Select(scan => new Scan(scan.ScanId, ToModel(scan.ScanType), scan.Location, scan.CourierId, scan.ScannedAtUtc, scan.Notes)).ToList();
    });

    public Task<Shipment> CreateShipmentAsync(string trackingNumber, ShipmentDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return CallAsync(async () => ToModel(await _api.CreateShipmentAsync(new CreateShipmentRequest
        {
            TrackingNumber = trackingNumber,
            RecipientName = details.RecipientName,
            RecipientPhone = details.RecipientPhone,
            RecipientAddress = details.RecipientAddress,
            City = details.City,
            WeightKg = details.WeightKg,
        })));
    }

    public Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return CallAsync(async () => ToModel(await _api.UpdateShipmentAsync(trackingNumber, new UpdateShipmentRequest
        {
            RecipientName = details.RecipientName,
            RecipientPhone = details.RecipientPhone,
            RecipientAddress = details.RecipientAddress,
            City = details.City,
            WeightKg = details.WeightKg,
        })));
    }

    public Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status) =>
        CallAsync(async () => ToModel(await _api.UpdateShipmentStatusAsync(trackingNumber, new UpdateStatusRequest { Status = Enum.Parse<TrackingStatus>(status.ToString()) })));

    public Task DeleteShipmentAsync(string trackingNumber) => CallAsync(async () =>
    {
        await _api.DeleteShipmentAsync(trackingNumber);
        return true;
    });

    /// <summary>Makes a call as the signed-in user. A 401 ends the session, whichever screen made the call.</summary>
    private async Task<T> CallAsync<T>(Func<Task<T>> call)
    {
        var user = User;
        try
        {
            return await call();
        }
        catch (Exception exception) when (ApiErrors.From(exception) is { } failure)
        {
            // Only the first 401 of this session: a late one must not end the session of whoever signed in after it.
            if (failure.Error == DataServiceError.SessionExpired && user is not null && ReferenceEquals(user, User))
            {
                SignOut();
                SessionExpired?.Invoke(this, EventArgs.Empty);
            }

            throw failure;
        }
    }

    private async Task<int> CountAsync(TrackingStatus? status) => (await _api.ListShipmentsAsync(page: 1, pageSize: 1, status)).TotalCount;

    // The names are the same on both sides, so a value is translated by its name and never by its number.
    private static TrackingStatus? ToApi(ShipmentStatus? status) => status is { } value ? Enum.Parse<TrackingStatus>(value.ToString()) : null;

    private static ScanType ToModel(TrackingScanType type) => Enum.Parse<ScanType>(type.ToString());

    private static Shipment ToModel(ShipmentResponse shipment) => new(
        shipment.TrackingNumber,
        Enum.Parse<ShipmentStatus>(shipment.Status.ToString()),
        shipment.WeightKg,
        shipment.Recipient.Name,
        shipment.Recipient.Phone,
        shipment.Recipient.Address,
        shipment.Recipient.City,
        shipment.LatestScan is { } scan ? new LatestScan(ToModel(scan.ScanType), scan.Location, scan.ScannedAtUtc) : null);
}

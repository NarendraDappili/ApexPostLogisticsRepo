using ApexPost.Courier.Api;
using ApexPost.Courier.Offline.Domain;
using ApexPost.Courier.Sync;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ApexPost.Courier.IntegrationTests.Sync;

/// <summary>
/// MOBILE-SECURITY.md, SF-24: a scan the server has taken leaves the device once Courier:Retention:KeepSyncedScansFor
/// has passed since the upload; a scan still to send, or one the server refused, stays. Before the fix every synced
/// scan stayed on the device for good, with the location and note the courier typed. The app's real composition runs
/// against the in-memory API.
/// </summary>
public sealed class ScanRetentionTests : IDisposable
{
    private readonly CourierAppRun _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task After_a_sync_the_scans_the_server_has_had_long_enough_leave_the_device()
    {
        _app.Api.RejectWhen = scan => (string?)scan["location"] == "Closed Depot" ? "The depot is closed." : null;
        using var host = Host("--Courier:Retention:KeepSyncedScansFor=00:00:00");
        var repository = host.Services.GetRequiredService<IScanRepository>();
        var accepted = Scan("APX-30000011", "Riverside Depot", "Left with the neighbour at number 14");
        var refused = Scan("APX-30000012", "Closed Depot", null);
        repository.Create(accepted);
        repository.Create(refused);

        var result = await host.Services.GetRequiredService<SyncService>().SyncNowAsync();

        Assert.Equal((1, 1), (result.Synced, result.Failed));
        Assert.True(_app.Api.Stored.ContainsKey(accepted.Id.Value), "The server has the scan that left the device.");
        Assert.Null(repository.GetById(accepted.Id));
        Assert.Equal(SyncStatus.Failed, Assert.Single(repository.ListAll()).SyncStatus);
    }

    [Fact]
    public async Task By_default_a_synced_scan_stays_on_the_device_for_now()
    {
        using var host = Host();
        var repository = host.Services.GetRequiredService<IScanRepository>();
        var scan = Scan("APX-30000013", "Riverside Depot", null);
        repository.Create(scan);

        await host.Services.GetRequiredService<SyncService>().SyncNowAsync();

        var kept = repository.GetById(scan.Id);
        Assert.NotNull(kept);
        Assert.Equal(SyncStatus.Synced, kept.SyncStatus);
        Assert.NotNull(kept.SyncedAtUtc);
        Assert.Equal(TimeSpan.FromDays(7), host.Services.GetRequiredService<IOptions<ScanRetentionOptions>>().Value.KeepSyncedScansFor);
    }

    [Fact]
    public void A_negative_retention_stops_the_start_with_its_reason()
    {
        var exception = Assert.Throws<OptionsValidationException>(() => Host("--Courier:Retention:KeepSyncedScansFor=-1.00:00:00"));

        Assert.Contains("Courier:Retention:KeepSyncedScansFor must not be negative.", exception.Message, StringComparison.Ordinal);
    }

    private IHost Host(params string[] settings)
    {
        var host = _app.CreateHost(TextReader.Null, TextWriter.Null, settings);
        host.Services.GetRequiredService<CourierSession>().SignIn("CR-001");
        host.Services.GetRequiredService<ITokenStore>().SaveAsync("fake-token-CR-001").AsTask().GetAwaiter().GetResult();
        return host;
    }

    private static ShipmentScan Scan(string trackingNumber, string location, string? notes) =>
        ShipmentScan.Record(trackingNumber, ScanType.Pickup, "CR-001", location, FixedTimes.Now.AddMinutes(-10), notes);
}

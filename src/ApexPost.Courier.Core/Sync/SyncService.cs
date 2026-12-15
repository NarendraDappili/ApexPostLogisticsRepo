using ApexPost.Courier.Offline.Domain;
using ApexPost.Courier.Offline.Sync;
using Microsoft.Extensions.Options;

namespace ApexPost.Courier.Sync;

/// <summary>
/// Runs the Part A outbox and records each run for the Sync Status screen. After each run it removes from the device
/// the scans the server has had for longer than <see cref="ScanRetentionOptions.KeepSyncedScansFor"/> (SF-24).
/// </summary>
public sealed class SyncService(OutboxService outbox, SyncHistory history, IScanRepository scans, IOptions<ScanRetentionOptions> retention, TimeProvider clock)
{
    /// <summary>Uploads the pending scans once. A run already in progress is not recorded twice.</summary>
    public async Task<OutboxSyncResult> SyncNowAsync(CancellationToken cancellationToken = default)
    {
        var result = await outbox.SyncPendingAsync(cancellationToken);
        if (result.AlreadyRunning) return result;

        history.Record(new SyncRun(clock.GetUtcNow(), result));
        scans.PurgeSyncedBefore(clock.GetUtcNow() - retention.Value.KeepSyncedScansFor);
        return result;
    }
}

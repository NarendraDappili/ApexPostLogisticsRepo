namespace ApexPost.Courier.Sync;

/// <summary>
/// The <c>Courier:Retention</c> configuration section: how long the device keeps a scan the server already has. The
/// scan's location and note are typed by the courier and may name a person, and the device's database is not
/// encrypted (SF-08), so the device keeps only what it still needs (MOBILE-SECURITY.md, SF-24).
/// </summary>
public sealed class ScanRetentionOptions
{
    public const string Section = "Courier:Retention";

    /// <summary>How long after the upload a synced scan stays on the device: 7 days unless configured.</summary>
    public TimeSpan KeepSyncedScansFor { get; set; } = TimeSpan.FromDays(7);
}

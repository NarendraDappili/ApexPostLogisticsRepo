namespace ApexPost.Branch.Services;

/// <summary>What the user feels after a scan, without looking at the screen.</summary>
public interface IScanFeedback
{
    /// <summary>One short vibration.</summary>
    void Accepted();

    /// <summary>One long vibration.</summary>
    void Rejected();
}

/// <summary>Vibrates where the device can; elsewhere the colour of the scanner's frame is the only feedback.</summary>
public sealed class ScanFeedback : IScanFeedback
{
    public void Accepted() => Vibrate(80);

    public void Rejected() => Vibrate(400);

    private static void Vibrate(int milliseconds)
    {
        if (Vibration.Default.IsSupported) Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(milliseconds));
    }
}

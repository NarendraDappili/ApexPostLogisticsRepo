namespace ApexPost.Branch.Models;

/// <summary>Where a CSV row stands on its way to the back end.</summary>
public enum ImportState
{
    /// <summary>It passed the app's checks and was not sent yet.</summary>
    Ready,

    /// <summary>It failed the app's checks and is never sent.</summary>
    Invalid,

    Sending,

    Created,

    /// <summary>The back end answered with an error, such as 400 or 409.</summary>
    Refused,
}

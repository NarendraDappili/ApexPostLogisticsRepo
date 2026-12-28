namespace ApexPost.Branch.Models;

/// <summary>The form of a tracking number: APX- and eight digits. Whether the shipment exists is for the API to say.</summary>
public static class TrackingNumbers
{
    public const string Prefix = "APX-";
    private const int Length = 12;

    public static bool IsComplete(string? text) =>
        text is { Length: Length } && text.StartsWith(Prefix, StringComparison.Ordinal) && text.AsSpan(Prefix.Length).IndexOfAnyExceptInRange('0', '9') < 0;

    /// <summary>
    /// The tracking number in a scanned code, or null when the code is something else. Nothing is added or left out, as
    /// <see cref="Clean"/> does for typing: that would turn the barcode of any product into a tracking number.
    /// </summary>
    public static string? FromCode(string? code) =>
        code?.Trim().ToUpperInvariant() is { } text && IsComplete(text) ? text : null;

    /// <summary>
    /// What is left of a text while it is typed or pasted: upper case, and only characters that can stand at their place.
    /// Someone who types just the digits gets the prefix, so "24000001" and "apx 24000001" both become APX-24000001.
    /// </summary>
    public static string Clean(string? text)
    {
        var clean = string.Empty;
        foreach (var character in (text ?? string.Empty).ToUpperInvariant())
        {
            if (clean.Length == Length) break;
            if (char.IsAsciiDigit(character)) clean = (clean.Length < Prefix.Length ? Prefix : clean) + character;
            else if (clean.Length < Prefix.Length && character == Prefix[clean.Length]) clean += character;
        }

        return clean;
    }
}

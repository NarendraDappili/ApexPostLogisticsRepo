using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;

namespace ApexPost.Admin.Api;

/// <summary>
/// The API names a field in its validation messages by its JSON name ("recipientPhone must have 7 to 15 digits…"),
/// which is the name a developer knows. Next to an input, the admin should read the input's label instead
/// ("Phone must have 7 to 15 digits…").
/// </summary>
public static class FieldMessages
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>The message with each whole-word mention of <paramref name="jsonName"/> replaced by <paramref name="label"/>, starting with a capital.</summary>
    public static string Readable(string message, string jsonName, string label)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(jsonName);
        ArgumentNullException.ThrowIfNull(label);

        var readable = Regex.Replace(message, $@"\b{Regex.Escape(jsonName)}\b", label.Replace("$", "$$", StringComparison.Ordinal),
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
        return readable.Length == 0 ? readable : char.ToUpperInvariant(readable[0]) + readable[1..];
    }

    /// <summary>The label of a form property: its [Display(Name)], or its name if it has none.</summary>
    public static string LabelOf(PropertyInfo property)
    {
        ArgumentNullException.ThrowIfNull(property);
        return property.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? property.Name;
    }
}

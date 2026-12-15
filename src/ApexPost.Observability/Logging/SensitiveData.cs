using System.Text.RegularExpressions;
using Serilog.Events;

namespace ApexPost.Observability.Logging;

/// <summary>
/// What counts as sensitive in a log event (OBSERVABILITY.md, "What is never logged"). Two checks:
/// <list type="bullet">
/// <item>By name: a property called like a secret or a piece of personal data is replaced, whatever its value.</item>
/// <item>By value: a JWT, a bearer token or an email address inside any text is replaced, wherever it appears, and so
/// is a data value that a SQL Server error message quotes (a duplicate key, a truncated value, a failed conversion).</item>
/// </list>
/// </summary>
public static partial class SensitiveData
{
    public const string Mask = "***";

    /// <summary>The value written instead of a sensitive one.</summary>
    public static readonly ScalarValue Redacted = new(Mask);

    // A property whose name contains one of these is a secret: Password, NewPassword, AccessToken, TokenType,
    // X-Api-Key, Authorization, Cookie, ConnectionString, SigningKey...
    private static readonly string[] SecretParts =
        ["password", "passwd", "secret", "token", "apikey", "authorization", "cookie", "connectionstring", "signingkey", "privatekey"];

    // Personal data, matched on the whole name so that RemoteIpAddress or ProductName stay readable. A bare "address"
    // is not on the list: the framework uses it for URLs (Kestrel's "Now listening on: {address}"); a person's address
    // is always logged under a name that says whose it is.
    private static readonly HashSet<string> PersonalNames = new(StringComparer.Ordinal)
    {
        "recipientname", "recipientaddress", "recipientphone", "recipientemail",
        "sendername", "senderaddress", "senderphone", "senderemail",
        "customername", "fullname", "email", "emailaddress", "phone", "phonenumber",
        "postaladdress", "homeaddress", "streetaddress", "deliveryaddress",
        "documentnumber", "dateofbirth",
    };

    /// <summary>True when a property with this name must never be written, whatever its value.</summary>
    public static bool IsSensitiveName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var normalised = string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        return PersonalNames.Contains(normalised) || SecretParts.Any(part => normalised.Contains(part, StringComparison.Ordinal));
    }

    /// <summary>
    /// Replaces JWTs, bearer tokens, the local part of email addresses and the data values SQL Server quotes in its
    /// errors. Returns the same instance when there is nothing to replace, so callers can tell cheaply whether anything
    /// changed. Fails closed: text too unusual to scan in time is replaced as a whole.
    /// </summary>
    public static string MaskText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length < 6) return text;
        try
        {
            var masked = Jwt().Replace(text, Mask);
            masked = Bearer().Replace(masked, "Bearer " + Mask);
            // The domain stays: operations-alerts@example.test becomes ***@example.test, which still says where it went.
            masked = Email().Replace(masked, Mask + "@$1");
            // "The duplicate key value is (ama@example.test)", "Truncated value: 'Ama Mens'", "Conversion failed when
            // converting the nvarchar value '12 Harbour Road' to data type int": the database echoes what it was sent.
            masked = SqlQuotedValue().Replace(masked, "${lead}" + Mask);
            return string.Equals(masked, text, StringComparison.Ordinal) ? text : masked;
        }
        catch (RegexMatchTimeoutException)
        {
            return Mask;
        }
    }

    // Three Base64url parts, the first starting with eyJ ({"): the shape of every JWT.
    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]{4,}\.[A-Za-z0-9_-]{4,}\.[A-Za-z0-9_-]*", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Jwt();

    [GeneratedRegex(@"\bBearer\s+(?!\*\*\*)[A-Za-z0-9._~+/=-]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 100)]
    private static partial Regex Bearer();

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@([A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,})", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Email();

    // The value after one of SQL Server's lead-ins, in brackets or quotes, up to the last closing one on the line.
    [GeneratedRegex(@"(?<lead>duplicate key value is |Truncated value: |converting the \w+ value )(?:\([^\r\n]*\)|'[^\r\n]*')", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex SqlQuotedValue();
}

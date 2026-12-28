using System.Globalization;
using System.Text;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Reads shipments from a CSV file: commas between the values, quotation marks around a value that contains one. The
/// first line names the columns, in any order; other columns are ignored.
/// <para>It checks what would waste a call: missing values, the form of the tracking number, the weight, and a number
/// that stands in the file twice. The other rules, such as the phone number's, stay with the API.</para>
/// </summary>
public static class ShipmentCsv
{
    // Decision D5: one call per row, so a file must stay small enough to wait for.
    public const int MaxRows = 200;

    /// <summary>Far more than so many rows need. A larger file is something else.</summary>
    public const int MaxBytes = 1024 * 1024;

    // The API's own limits for a parcel.
    private const decimal MinWeightKg = 0.1m;
    private const decimal MaxWeightKg = 70m;

    private static readonly string[] Columns =
    [
        ApiFields.TrackingNumber,
        ApiFields.RecipientName,
        ApiFields.RecipientPhone,
        ApiFields.RecipientAddress,
        ApiFields.City,
        ApiFields.WeightKg,
    ];

    /// <summary>The first line of the file, as the page and the messages show it.</summary>
    public static string Header { get; } = string.Join(",", Columns);

    public static ImportFile Read(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length > MaxBytes) return Unusable("The file is too large. Choose a CSV file of up to 1 MB.");
        if (!TrySplit(Decode(content), out var records, out var openLine))
        {
            return Unusable($"A quotation mark opens on line {openLine} and never closes. Correct the file and choose it again.");
        }

        if (records.Count == 0) return Unusable("The file is empty.");

        var names = records[0].Values;
        var positions = Columns.Select(column => names.FindIndex(name => name.Equals(column, StringComparison.OrdinalIgnoreCase))).ToArray();
        var missing = Columns.Where((_, i) => positions[i] < 0).ToList();
        if (missing.Count > 0) return Unusable($"The first line must name the columns, with commas between them. Missing: {string.Join(", ", missing)}.");
        if (records.Count == 1) return Unusable("The file has column names but no shipments.");
        if (records.Count - 1 > MaxRows) return Unusable($"The file has {records.Count - 1} rows. Import up to {MaxRows} at a time.");

        var lineOf = new Dictionary<string, int>();
        return new ImportFile(records.Skip(1).Select(record => ReadRow(record, names.Count, positions, lineOf)).ToList());
    }

    private static ImportFile Unusable(string problem) => new([], problem);

    /// <param name="lineOf">The valid numbers so far, with their lines.</param>
    private static CsvRow ReadRow(Record record, int expected, int[] positions, Dictionary<string, int> lineOf)
    {
        var values = positions.Select(position => position < record.Values.Count ? record.Values[position] : string.Empty).ToArray();
        var (number, name, phone, address, city, weightText) = (values[0], values[1], values[2], values[3], values[4], values[5]);
        var summary = string.Join(" · ", new[] { name, city, weightText.Length > 0 ? $"{weightText} kg" : string.Empty }.Where(text => text.Length > 0));

        // With a value too few or too many, the others may stand in the wrong columns, so nothing more is said about them.
        if (record.Values.Count != expected)
        {
            return new CsvRow(record.Line, number, summary, null, $"The row has {record.Values.Count} values instead of {expected}.");
        }

        var problems = new List<string>();
        foreach (var (value, label) in new[] { (number, "Tracking number"), (name, "Name"), (phone, "Phone"), (address, "Address"), (city, "City"), (weightText, "Weight") })
        {
            if (value.Length == 0) problems.Add($"{label} is missing.");
        }

        var trackingNumber = TrackingNumbers.FromCode(number);
        if (trackingNumber is null && number.Length > 0) problems.Add("Tracking number must be APX- followed by eight digits.");
        if (trackingNumber is not null && lineOf.TryGetValue(trackingNumber, out var line)) problems.Add($"The same tracking number is on line {line}.");

        // No decimal comma: "1,200" could mean 1.2 or 1200, and the wrong guess would be saved without a word.
        if (!decimal.TryParse(weightText, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var weight))
        {
            if (weightText.Length > 0) problems.Add("Weight must be a number, for example 2.5.");
        }
        else if (weight is < MinWeightKg or > MaxWeightKg)
        {
            problems.Add("Weight must be between 0.1 and 70 kg.");
        }

        if (problems.Count > 0) return new CsvRow(record.Line, trackingNumber ?? number, summary, null, string.Join(" ", problems));
        lineOf.Add(trackingNumber!, record.Line);
        return new CsvRow(record.Line, trackingNumber!, summary, new ShipmentDetails(name, phone, address, city, weight), null);
    }

    /// <summary>UTF-8, or the older encoding in which Excel saves "CSV (Comma delimited)".</summary>
    private static string Decode(byte[] content)
    {
        try
        {
            return Decode(content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true));
        }
        catch (DecoderFallbackException)
        {
            return Decode(content, Encoding.Latin1);
        }
    }

    private static string Decode(byte[] content, Encoding encoding)
    {
        using var reader = new StreamReader(new MemoryStream(content), encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>Splits the text into records. A quoted value may hold commas, line breaks and doubled quotation marks.</summary>
    private static bool TrySplit(string text, out List<Record> records, out int openLine)
    {
        records = [];
        openLine = 0;
        var values = new List<string>();
        var value = new StringBuilder();
        var (line, startLine, isQuoted) = (1, 1, false);

        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (character == '\n') line++;

            if (isQuoted)
            {
                if (character != '"') value.Append(character);
                else if (i + 1 < text.Length && text[i + 1] == '"') value.Append(text[++i]);
                else isQuoted = false;
            }
            else if (character == '"' && string.IsNullOrWhiteSpace(value.ToString()))
            {
                (isQuoted, openLine) = (true, line);
                value.Clear();
            }
            else if (character == ',') EndValue();
            else if (character == '\n') EndRecord(records);
            else value.Append(character);
        }

        if (isQuoted) return false;
        EndRecord(records);
        return true;

        void EndValue()
        {
            values.Add(value.ToString().Trim());
            value.Clear();
        }

        void EndRecord(List<Record> target)
        {
            EndValue();
            // Excel writes rows of nothing but commas for lines that once had content.
            if (values.Exists(text => text.Length > 0)) target.Add(new Record(startLine, values));
            values = [];
            startLine = line;
        }
    }

    private sealed record Record(int Line, List<string> Values);
}

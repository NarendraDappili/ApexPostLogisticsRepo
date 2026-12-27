namespace ApexPost.Branch.Models;

/// <summary>
/// One row of a CSV file. It has either the details of a shipment, ready to be sent, or the problem that keeps it out.
/// </summary>
/// <param name="Line">Its line in the file, so the user can find it there.</param>
/// <param name="TrackingNumber">As it stands in the file when it is not valid.</param>
/// <param name="Summary">Name, city and weight, as they stand in the file.</param>
public sealed record CsvRow(int Line, string TrackingNumber, string Summary, ShipmentDetails? Details, string? Problem);

/// <summary>A CSV file after reading: its rows, or the problem that makes the whole file unusable.</summary>
public sealed record ImportFile(IReadOnlyList<CsvRow> Rows, string? Problem = null);

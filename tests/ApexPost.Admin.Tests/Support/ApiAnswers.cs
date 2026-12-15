using ApexPost.Client;

namespace ApexPost.Admin.Tests.Support;

/// <summary>Shipments, scans and error answers shaped like the API's, for the page tests. Fictional data only.</summary>
internal static class ApiAnswers
{
    public const string TraceId = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";

    public static ShipmentResponse Shipment(string trackingNumber = "APX-24000001", TrackingStatus status = TrackingStatus.Created, string city = "Portside") => new()
    {
        TrackingNumber = trackingNumber,
        Status = status,
        WeightKg = 2.5m,
        Recipient = new RecipientResponse { Name = "Ama Mensah", Phone = "+44 20 7946 0000", Address = "12 Harbour Road", City = city },
    };

    public static ScanResponse Scan(TrackingScanType type, string location, int minutesAgo) => new()
    {
        ScanId = Guid.NewGuid().ToString(),
        ScanType = type,
        Location = location,
        CourierId = "CR-1042",
        ScannedAtUtc = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero).AddMinutes(-minutesAgo),
        ReceivedAtUtc = new DateTimeOffset(2026, 12, 14, 9, 5, 0, TimeSpan.Zero),
    };

    public static PagedResponseOfShipmentResponse Page(int totalCount, params ShipmentResponse[] items)
    {
        var page = new PagedResponseOfShipmentResponse { Page = 1, PageSize = 20, TotalCount = totalCount, TotalPages = Math.Max(1, (totalCount + 19) / 20) };
        foreach (var item in items) page.Items.Add(item);
        return page;
    }

    public static ApexPostApiException<ProblemDetails> Problem(int status, string detail) =>
        new("refused", status, null, new Dictionary<string, IEnumerable<string>>(),
            new ProblemDetails { Status = status, Title = "Refused", Detail = detail, AdditionalProperties = new Dictionary<string, object> { ["traceId"] = TraceId } }, null);

    public static ApexPostApiException<ValidationProblemDetails> Invalid(params (string Field, string Message)[] errors) =>
        new("invalid", 400, null, new Dictionary<string, IEnumerable<string>>(),
            new ValidationProblemDetails
            {
                Status = 400,
                Title = "One or more validation errors occurred.",
                Errors = errors.GroupBy(error => error.Field).ToDictionary(group => group.Key, group => (ICollection<string>)[.. group.Select(error => error.Message)]),
                AdditionalProperties = new Dictionary<string, object> { ["traceId"] = TraceId },
            }, null);
}

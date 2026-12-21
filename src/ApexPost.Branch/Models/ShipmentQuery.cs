namespace ApexPost.Branch.Models;

/// <summary>Which shipments to list. The API does the filtering and the paging.</summary>
public sealed record ShipmentQuery(int Page = 1, int PageSize = 20, ShipmentStatus? Status = null, string? City = null);

/// <summary>One page of shipments, with the totals needed to move to the others.</summary>
public sealed record ShipmentPage(IReadOnlyList<Shipment> Items, int Page, int TotalCount, int TotalPages);

/// <summary>The dashboard's numbers.</summary>
public sealed record ShipmentTotals(int All, int InTransit, int Delivered, int Failed);

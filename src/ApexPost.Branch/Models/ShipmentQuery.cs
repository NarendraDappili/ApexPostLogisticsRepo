namespace ApexPost.Branch.Models;

/// <summary>Which shipments to list. The API does the filtering and the paging.</summary>
public sealed record ShipmentQuery(int Page = 1, int PageSize = 20, ShipmentStatus? Status = null, string? City = null);

/// <summary>One page of shipments, with the totals needed to move to the others.</summary>
public sealed record ShipmentPage(IReadOnlyList<Shipment> Items, int Page, int TotalCount, int TotalPages);

/// <summary>
/// The dashboard's numbers. Created counts the shipments that wait for their pickup: it is the closest the API can give
/// to "shipments today", because a shipment has no created date to filter by.
/// </summary>
public sealed record ShipmentTotals(int Created, int InTransit, int Delivered, int Failed);

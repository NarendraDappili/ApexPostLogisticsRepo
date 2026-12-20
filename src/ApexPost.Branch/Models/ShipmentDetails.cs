namespace ApexPost.Branch.Models;

/// <summary>What staff type in the form. The API checks it; a shipment exists only once the API has accepted this.</summary>
public sealed record ShipmentDetails(string RecipientName, string RecipientPhone, string RecipientAddress, string City, decimal WeightKg);

namespace ApexPost.Branch.Models;

/// <summary>Where a shipment is. The names are the API's own (TrackingStatus); the API decides which change is allowed.</summary>
public enum ShipmentStatus
{
    Created,
    PickedUp,
    InTransit,
    OutForDelivery,
    Delivered,
    Failed,
}

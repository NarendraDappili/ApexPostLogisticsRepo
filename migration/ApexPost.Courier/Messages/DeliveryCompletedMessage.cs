namespace ApexPost.Courier.Messages;

/// <summary>A delivery was marked as delivered on the details page.</summary>
public sealed record DeliveryCompletedMessage(string TrackingNumber);

using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApexPost.Courier.Models;

/// <summary>One delivery. Only its status changes while the app runs, and then its row in the list changes with it.</summary>
public sealed partial class Delivery : ObservableObject
{
    public const string Delivered = "Delivered";

    [JsonPropertyName("trackingNumber")]
    public required string TrackingNumber { get; init; }

    [JsonPropertyName("recipientName")]
    public required string RecipientName { get; init; }

    [JsonPropertyName("address")]
    public required string Address { get; init; }

    [JsonPropertyName("city")]
    public required string City { get; init; }

    [JsonPropertyName("weightKg")]
    public double WeightKg { get; init; }

    [JsonPropertyName("status")]
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDelivered))]
    public required partial string Status { get; set; }

    [JsonPropertyName("dueBy")]
    public DateTime DueBy { get; init; }

    [JsonIgnore]
    public bool IsDelivered => Status == Delivered;
}

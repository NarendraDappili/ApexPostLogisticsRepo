using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ApexPost.Domain.Enums;

namespace ApexPost.Api.Contracts.V2;

// The one shipment request that differs from v1's: only v2's responses give a row version, so only v2 takes one back.

/// <summary>The status to move a shipment to, and the version of the shipment it was decided on.</summary>
public sealed class UpdateStatusRequest
{
    // Eight bytes as Base64. Its content is not checked: a version that was never given out is simply not the current one.
    private const int RowVersionLength = 12;

    /// <summary>The next status: PickedUp, InTransit, OutForDelivery, Delivered or Failed. Its number (1 to 5) is accepted too.</summary>
    /// <example>PickedUp</example>
    [Required]
    [EnumDataType(typeof(TrackingStatus), ErrorMessage = ShipmentListQuery.UnknownStatus)]
    [JsonConverter(typeof(JsonStringEnumConverter<TrackingStatus>))]
    public TrackingStatus? Status { get; init; }

    /// <summary>Optional: the rowVersion of the shipment as the caller last read it. If the stored shipment is newer, nothing changes and the answer is a 409 with the stored shipment.</summary>
    /// <example>null</example>
    [StringLength(RowVersionLength, MinimumLength = RowVersionLength, ErrorMessage = "{0} must be the rowVersion of a shipment, as the API returned it.")]
    public string? RowVersion { get; init; }
}

using System.Net.Mime;
using ApexPost.Api.Contracts.V2;
using ApexPost.Api.Security;
using ApexPost.Api.Versioning;
using ApexPost.Application.Tracking;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.Controllers.V2;

/// <summary>
/// Parcels received at a branch counter (Week 10). In version 2 only, because version 1 is deprecated and gets nothing
/// new. /api/intakes without a version answers as version 2 (Program.cs).
/// Documented the same way as <see cref="ShipmentsController"/>.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V2)]
[Route("api/v{version:apiVersion}/intakes")]
[Tags("Intakes")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, MediaTypeNames.Application.ProblemJson)]
public sealed class IntakesController(ShipmentTrackingService tracking) : ControllerBase
{
    /// <remarks>
    /// Records that a counter received the parcel: its condition, notes, place and time. The shipment's status does not
    /// change, and a shipment can have several intakes. A shipment with an intake can no longer be deleted.
    /// </remarks>
    /// <param name="request">The tracking number, the condition, the optional notes and position, and the time.</param>
    /// <response code="201">Stored. The body is the intake with the ID the server gave it.</response>
    /// <response code="400">A field is missing or invalid; the errors name each one.</response>
    /// <response code="403">The access token has neither the Courier nor the Admin role.</response>
    /// <response code="404">No shipment has this tracking number.</response>
    /// <response code="415">The body is not application/json.</response>
    /// <response code="500">An unexpected server error. Quote the traceId when reporting it.</response>
    [Authorize(Roles = ApiRoles.CourierOrAdmin)]
    [HttpPost(Name = "RecordIntake")]
    [Consumes(MediaTypeNames.Application.Json)]
    [EndpointSummary("Record a parcel received at a counter")]
    [ProducesResponseType<IntakeResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<IntakeResponse>> RecordIntake(RecordIntakeRequest request, CancellationToken cancellationToken) =>
        // No Location header: an intake has no address of its own to read it back from.
        StatusCode(StatusCodes.Status201Created, IntakeResponse.From(await tracking.RecordIntakeAsync(request.ToApplication(), cancellationToken)));
}

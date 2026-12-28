using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Trips;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/trips")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TripsController(ITripCatalog trips, ITripGeneration planning) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<TripSummary>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<TripSummary>> List(CancellationToken cancellationToken, int page = 1, int pageSize = 24) =>
        trips.ListAsync(page, pageSize, cancellationToken);

    [HttpGet("{id:guid}", Name = "GetTrip")]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    public Task<TripDetail> Get(Guid id, CancellationToken cancellationToken) => trips.GetAsync(id, cancellationToken);

    [HttpPost]
    [RequestSizeLimit(262144)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TripDetail>> Create(CreateTripRequest request, CancellationToken cancellationToken)
    {
        var trip = await trips.CreateAsync(request, cancellationToken);
        return CreatedAtRoute("GetTrip", new { id = trip.Id }, trip);
    }

    [HttpPatch("{id:guid}")]
    [RequestSizeLimit(262144)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<TripDetail> Edit(Guid id, EditTripRequest request, CancellationToken cancellationToken) =>
        trips.EditAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] long expectedVersion, CancellationToken cancellationToken)
    {
        await trips.DeleteAsync(id, expectedVersion, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/generate")]
    [RequestSizeLimit(2048)]
    [EnableRateLimiting("owner-stylist")]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TripDetail> Generate(Guid id, ExpectedVersionRequest request, CancellationToken cancellationToken) =>
        planning.GenerateAsync(id, request.ExpectedVersion, cancellationToken);

    [HttpPost("{id:guid}/packing")]
    [RequestSizeLimit(4096)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    public Task<TripDetail> AddPacking(Guid id, AddPackingRequest request, CancellationToken cancellationToken) =>
        trips.AddPackingAsync(id, request, cancellationToken);

    [HttpPatch("{id:guid}/packing/{entryId:guid}")]
    [RequestSizeLimit(4096)]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    public Task<TripDetail> EditPacking(Guid id, Guid entryId, EditPackingRequest request, CancellationToken cancellationToken) =>
        trips.EditPackingAsync(id, entryId, request, cancellationToken);

    [HttpDelete("{id:guid}/packing/{entryId:guid}")]
    [ProducesResponseType<TripDetail>(StatusCodes.Status200OK)]
    public Task<TripDetail> RemovePacking(Guid id, Guid entryId, [FromQuery] long expectedVersion, CancellationToken cancellationToken) =>
        trips.RemovePackingAsync(id, entryId, expectedVersion, cancellationToken);
}

using EventManagement.Api.Security;
using EventManagement.Application.Dtos;
using EventManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Api.Controllers;

[ApiController]
[Route("api/events")]
public class EventsController : ControllerBase
{
    private readonly IEventService _events;
    private readonly IBookingService _bookings;

    public EventsController(IEventService events, IBookingService bookings)
    {
        _events = events;
        _bookings = bookings;
    }

    /// <summary>Public list of published events. With manage=true: the caller's own events (all events for Super Admin).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<EventDto>>> Search(
        [FromQuery] string? search, [FromQuery] string? category, [FromQuery] bool upcoming = false,
        [FromQuery] bool manage = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        if (manage && User.Identity?.IsAuthenticated != true) return Unauthorized();
        return Ok(await _events.SearchAsync(new EventSearchRequest(search, category, upcoming, manage, page, pageSize), ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EventDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await _events.GetAsync(id, ct));

    [Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
    [HttpPost]
    public async Task<ActionResult<EventDto>> Create(EventRequest request, CancellationToken ct)
    {
        var created = await _events.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<EventDto>> Update(Guid id, EventRequest request, CancellationToken ct) =>
        Ok(await _events.UpdateAsync(id, request, ct));

    [Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
    [HttpPost("{id:guid}/publish")]
    public async Task<ActionResult<EventDto>> Publish(Guid id, CancellationToken ct) =>
        Ok(await _events.PublishAsync(id, ct));

    [Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<EventDto>> Cancel(Guid id, CancellationToken ct) =>
        Ok(await _events.CancelAsync(id, ct));

    [Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _events.DeleteAsync(id, ct);
        return NoContent();
    }

    [Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
    [HttpGet("{id:guid}/participants")]
    public async Task<ActionResult<IReadOnlyList<ParticipantDto>>> Participants(Guid id, CancellationToken ct) =>
        Ok(await _events.GetParticipantsAsync(id, ct));

    /// <summary>Register for an event. Returns Confirmed, or Waitlisted when the event is full.</summary>
    [Authorize]
    [HttpPost("{id:guid}/book")]
    public async Task<ActionResult<BookingDto>> Book(Guid id, CancellationToken ct) =>
        Ok(await _bookings.BookAsync(id, ct));
}

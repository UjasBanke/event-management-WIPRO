using EventManagement.Api.Security;
using EventManagement.Application.Dtos;
using EventManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/bookings")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookings;
    public BookingsController(IBookingService bookings) => _bookings = bookings;

    /// <summary>Booking history of the signed-in user.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> Mine(CancellationToken ct) =>
        Ok(await _bookings.GetMineAsync(ct));

    /// <summary>Cancel a booking (the owner, the event's organiser or a Super Admin).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<BookingDto>> Cancel(Guid id, CancellationToken ct) =>
        Ok(await _bookings.CancelAsync(id, ct));

    [Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
    [HttpPost("{id:guid}/attendance")]
    public async Task<IActionResult> Attendance(Guid id, AttendanceRequest request, CancellationToken ct)
    {
        await _bookings.SetAttendanceAsync(id, request.Attended, ct);
        return NoContent();
    }
}

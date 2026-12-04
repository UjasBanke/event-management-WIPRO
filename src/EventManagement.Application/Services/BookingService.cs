using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public interface IBookingService
{
    Task<BookingDto> BookAsync(Guid eventId, CancellationToken ct = default);
    Task<BookingDto> CancelAsync(Guid bookingId, CancellationToken ct = default);
    Task<IReadOnlyList<BookingDto>> GetMineAsync(CancellationToken ct = default);
    Task SetAttendanceAsync(Guid bookingId, bool attended, CancellationToken ct = default);
}

public sealed class BookingService : IBookingService
{
    private readonly IEventRepository _events;
    private readonly IBookingRepository _bookings;
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _user;
    private readonly SeatAllocator _seats;

    public BookingService(IEventRepository events, IBookingRepository bookings, INotificationRepository notifications,
                          IUnitOfWork uow, ICurrentUser user, SeatAllocator seats)
    {
        _events = events;
        _bookings = bookings;
        _notifications = notifications;
        _uow = uow;
        _user = user;
        _seats = seats;
    }

    public Task<BookingDto> BookAsync(Guid eventId, CancellationToken ct = default) =>
        ConcurrencyRetry.RunAsync(_uow, async () =>
        {
            var userId = _user.RequireUserId();
            var ev = await _events.GetAsync(eventId, ct) ?? throw new NotFoundException("Event not found.");
            if (!ev.IsOpenForBooking(DateTime.UtcNow))
                throw new DomainException("This event is not open for booking.");

            var existing = await _bookings.FindAsync(eventId, userId, ct);
            if (existing is not null && existing.Status != BookingStatus.Cancelled)
                throw new ConflictException("You have already registered for this event.");

            // Capacity control: seats taken are counted in the DB; the event's Version token
            // makes a concurrent booking fail and retry instead of overbooking.
            var confirmed = await _bookings.CountConfirmedAsync(eventId, ct);
            var status = confirmed < ev.Capacity ? BookingStatus.Confirmed : BookingStatus.Waitlisted;

            Booking booking;
            if (existing is null)
            {
                booking = new Booking(eventId, userId, status);
                await _bookings.AddAsync(booking, ct);
            }
            else
            {
                existing.Reactivate(status);
                booking = existing;
            }
            ev.Touch();

            var (title, message) = status == BookingStatus.Confirmed
                ? ("Booking confirmed", $"You're registered for \"{ev.Title}\" on {ev.StartsAtUtc:dd MMM yyyy HH:mm} UTC.")
                : ("Added to waitlist", $"\"{ev.Title}\" is full. You're on the waitlist and will be confirmed automatically if a seat opens up.");
            await _notifications.AddAsync(new Notification(userId, title, message), ct);

            await _uow.SaveChangesAsync(ct);
            return await ToDtoAsync(booking, ev, ct);
        });

    public Task<BookingDto> CancelAsync(Guid bookingId, CancellationToken ct = default) =>
        ConcurrencyRetry.RunAsync(_uow, async () =>
        {
            var userId = _user.RequireUserId();
            var booking = await _bookings.GetAsync(bookingId, ct) ?? throw new NotFoundException("Booking not found.");
            var ev = booking.Event ?? throw new NotFoundException("Event not found.");

            var isOwner = booking.UserId == userId;
            if (!isOwner && !Access.CanManage(_user, ev)) throw new ForbiddenException();
            if (isOwner && ev.StartsAtUtc <= DateTime.UtcNow)
                throw new DomainException("You cannot cancel a booking after the event has started.");

            // Read the seat count *before* changing anything so the result never depends on flush order.
            var wasConfirmed = booking.Status == BookingStatus.Confirmed;
            var confirmedBefore = await _bookings.CountConfirmedAsync(ev.Id, ct);
            booking.Cancel();
            ev.Touch();

            await _notifications.AddAsync(new Notification(booking.UserId, "Booking cancelled",
                $"Your booking for \"{ev.Title}\" has been cancelled."), ct);

            if (wasConfirmed && ev.Status == EventStatus.Published)
            {
                await _seats.PromoteWaitlistAsync(ev, confirmedBefore - 1, ct);
            }

            await _uow.SaveChangesAsync(ct);
            return await ToDtoAsync(booking, ev, ct);
        });

    public async Task<IReadOnlyList<BookingDto>> GetMineAsync(CancellationToken ct = default)
    {
        var userId = _user.RequireUserId();
        var list = await _bookings.GetForUserAsync(userId, ct);
        var result = new List<BookingDto>();
        foreach (var booking in list)
        {
            if (booking.Event is null) continue;
            result.Add(await ToDtoAsync(booking, booking.Event, ct));
        }
        return result;
    }

    public async Task SetAttendanceAsync(Guid bookingId, bool attended, CancellationToken ct = default)
    {
        var booking = await _bookings.GetAsync(bookingId, ct) ?? throw new NotFoundException("Booking not found.");
        var ev = booking.Event ?? throw new NotFoundException("Event not found.");
        Access.EnsureCanManage(_user, ev);
        booking.MarkAttendance(attended);
        await _uow.SaveChangesAsync(ct);
    }

    private async Task<BookingDto> ToDtoAsync(Booking b, Event ev, CancellationToken ct)
    {
        int? position = b.Status == BookingStatus.Waitlisted ? await _bookings.GetWaitlistPositionAsync(b, ct) : null;
        return new BookingDto(b.Id, ev.Id, ev.Title, ev.Location, ev.StartsAtUtc,
            ev.GetEffectiveStatus(DateTime.UtcNow).ToString(), b.Status.ToString(), position, b.CreatedAtUtc, b.Attended);
    }
}

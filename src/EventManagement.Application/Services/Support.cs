using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Services;

internal static class Access
{
    public static bool CanManage(ICurrentUser user, Event ev) =>
        user.IsInRole(Roles.SuperAdmin) || (user.IsInRole(Roles.Organiser) && user.UserId == ev.OrganiserId);

    public static void EnsureCanManage(ICurrentUser user, Event ev)
    {
        if (!CanManage(user, ev))
            throw new ForbiddenException("You can only manage events that you organise.");
    }

    public static void EnsureOrganiserOrAdmin(ICurrentUser user)
    {
        if (!user.IsInRole(Roles.Organiser) && !user.IsInRole(Roles.SuperAdmin))
            throw new ForbiddenException("Only organisers and administrators can do this.");
    }
}

/// <summary>Re-runs an operation (from a clean state) when another request changed the same event.</summary>
internal static class ConcurrencyRetry
{
    public static async Task<T> RunAsync<T>(IUnitOfWork uow, Func<Task<T>> action, int attempts = 3)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return await action(); }
            catch (ConcurrencyException) when (attempt < attempts) { uow.DiscardChanges(); }
        }
    }
}

public static class EventMapper
{
    public static EventDto ToDto(EventSummary s, DateTime utcNow)
    {
        var e = s.Event;
        return new EventDto(
            e.Id, e.Title, e.Description, e.Category.ToString(), e.Location,
            e.StartsAtUtc, e.EndsAtUtc, e.Capacity, e.GetEffectiveStatus(utcNow).ToString(), e.OrganiserId,
            s.Confirmed, s.Waitlisted, Math.Max(0, e.Capacity - s.Confirmed), e.IsOpenForBooking(utcNow));
    }
}

/// <summary>Moves people from the waitlist into free seats, oldest first.</summary>
public sealed class SeatAllocator
{
    private readonly IBookingRepository _bookings;
    private readonly INotificationRepository _notifications;

    public SeatAllocator(IBookingRepository bookings, INotificationRepository notifications)
    {
        _bookings = bookings;
        _notifications = notifications;
    }

    /// <param name="confirmedCount">Confirmed bookings that will exist once pending changes are saved.</param>
    public async Task<int> PromoteWaitlistAsync(Event ev, int confirmedCount, CancellationToken ct)
    {
        var free = ev.Capacity - confirmedCount;
        if (free <= 0) return 0;

        var waiting = await _bookings.GetWaitlistAsync(ev.Id, free, ct);
        foreach (var booking in waiting)
        {
            booking.PromoteFromWaitlist();
            await _notifications.AddAsync(new Notification(booking.UserId, "You got a seat!",
                $"A seat opened up for \"{ev.Title}\". Your booking is now confirmed."), ct);
        }
        if (waiting.Count > 0) ev.Touch();
        return waiting.Count;
    }
}

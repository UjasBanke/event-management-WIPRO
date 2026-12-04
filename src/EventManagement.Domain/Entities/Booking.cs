using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Booking
{
    private Booking() { } // EF Core

    public Booking(Guid eventId, Guid userId, BookingStatus status)
    {
        Id = Guid.NewGuid();
        EventId = eventId;
        UserId = userId;
        Status = status;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid EventId { get; private set; }
    public Guid UserId { get; private set; }
    public BookingStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public bool Attended { get; private set; }

    public Event? Event { get; private set; }

    public void Cancel()
    {
        if (Status == BookingStatus.Cancelled) throw new DomainException("Booking is already cancelled.");
        Status = BookingStatus.Cancelled;
        CancelledAtUtc = DateTime.UtcNow;
        Attended = false;
    }

    /// <summary>Re-use a previously cancelled booking row (keeps one row per user/event).</summary>
    public void Reactivate(BookingStatus status)
    {
        if (Status != BookingStatus.Cancelled) throw new DomainException("Booking is already active.");
        Status = status;
        CreatedAtUtc = DateTime.UtcNow; // goes to the back of the waitlist
        CancelledAtUtc = null;
    }

    public void PromoteFromWaitlist()
    {
        if (Status != BookingStatus.Waitlisted) throw new DomainException("Only waitlisted bookings can be promoted.");
        Status = BookingStatus.Confirmed;
    }

    public void MarkAttendance(bool attended)
    {
        if (Status != BookingStatus.Confirmed) throw new DomainException("Only confirmed bookings can be checked in.");
        Attended = attended;
    }
}

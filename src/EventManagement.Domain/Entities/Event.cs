using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

public class Event
{
    private Event() { } // EF Core

    public Event(string title, string description, EventCategory category, string location,
                 DateTime startsAtUtc, DateTime endsAtUtc, int capacity, Guid organiserId)
    {
        Id = Guid.NewGuid();
        OrganiserId = organiserId;
        CreatedAtUtc = DateTime.UtcNow;
        Status = EventStatus.Draft;
        Update(title, description, category, location, startsAtUtc, endsAtUtc, capacity, 0);
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public EventCategory Category { get; private set; }
    public string Location { get; private set; } = string.Empty;
    public DateTime StartsAtUtc { get; private set; }
    public DateTime EndsAtUtc { get; private set; }
    public int Capacity { get; private set; }
    public EventStatus Status { get; private set; }
    public Guid OrganiserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public bool ReminderSent { get; private set; }

    /// <summary>Optimistic concurrency token. Bumped on every booking change so two
    /// people can never take the last seat at the same time.</summary>
    public int Version { get; private set; }

    public ICollection<Booking> Bookings { get; private set; } = new List<Booking>();

    public void Update(string title, string description, EventCategory category, string location,
                       DateTime startsAtUtc, DateTime endsAtUtc, int capacity, int currentConfirmed)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Title is required.");
        if (string.IsNullOrWhiteSpace(location)) throw new DomainException("Location is required.");
        if (endsAtUtc <= startsAtUtc) throw new DomainException("End time must be after start time.");
        if (capacity < 1) throw new DomainException("Capacity must be at least 1.");
        if (capacity < currentConfirmed)
            throw new DomainException($"Capacity cannot be lower than the {currentConfirmed} confirmed bookings.");
        if (Status is EventStatus.Cancelled) throw new DomainException("A cancelled event cannot be edited.");

        Title = title.Trim();
        Description = description?.Trim() ?? string.Empty;
        Category = category;
        Location = location.Trim();
        StartsAtUtc = DateTime.SpecifyKind(startsAtUtc, DateTimeKind.Utc);
        EndsAtUtc = DateTime.SpecifyKind(endsAtUtc, DateTimeKind.Utc);
        Capacity = capacity;
    }

    public void Publish()
    {
        if (Status != EventStatus.Draft) throw new DomainException("Only draft events can be published.");
        if (EndsAtUtc <= DateTime.UtcNow) throw new DomainException("Cannot publish an event that has already ended.");
        Status = EventStatus.Published;
    }

    public void Cancel()
    {
        if (Status == EventStatus.Cancelled) throw new DomainException("Event is already cancelled.");
        Status = EventStatus.Cancelled;
    }

    public void MarkReminderSent() => ReminderSent = true;

    /// <summary>Call whenever a booking for this event changes, to trigger the concurrency check.</summary>
    public void Touch() => Version++;

    public EventStatus GetEffectiveStatus(DateTime utcNow) =>
        Status == EventStatus.Published && EndsAtUtc < utcNow ? EventStatus.Completed : Status;

    public bool IsOpenForBooking(DateTime utcNow) =>
        Status == EventStatus.Published && StartsAtUtc > utcNow;
}

using EventManagement.Application.Dtos;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Abstractions;

public sealed record EventQuery(
    string? Search = null, EventCategory? Category = null, bool UpcomingOnly = false,
    Guid? OrganiserId = null, bool PublishedOnly = true, int Page = 1, int PageSize = 12);

/// <summary>An event together with booking counters (computed in the database).</summary>
public sealed record EventSummary(Event Event, int Confirmed, int Waitlisted, int Cancelled, int Attended);

public interface IEventRepository
{
    Task<Event?> GetAsync(Guid id, CancellationToken ct = default);
    Task<EventSummary?> GetSummaryAsync(Guid id, CancellationToken ct = default);
    Task<(IReadOnlyList<EventSummary> Items, int Total)> SearchAsync(EventQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<EventSummary>> ListSummariesAsync(Guid? organiserId, CancellationToken ct = default);
    Task<IReadOnlyList<Event>> GetDueForReminderAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task AddAsync(Event ev, CancellationToken ct = default);
    void Remove(Event ev);
}

public interface IBookingRepository
{
    /// <summary>Returns the booking with its Event loaded.</summary>
    Task<Booking?> GetAsync(Guid id, CancellationToken ct = default);
    Task<Booking?> FindAsync(Guid eventId, Guid userId, CancellationToken ct = default);
    Task<int> CountConfirmedAsync(Guid eventId, CancellationToken ct = default);
    Task<int> CountAllAsync(Guid eventId, CancellationToken ct = default);
    /// <summary>Waitlisted bookings, oldest first.</summary>
    Task<IReadOnlyList<Booking>> GetWaitlistAsync(Guid eventId, int take, CancellationToken ct = default);
    /// <summary>1-based position of a waitlisted booking in its event's queue.</summary>
    Task<int> GetWaitlistPositionAsync(Booking booking, CancellationToken ct = default);
    /// <summary>Confirmed + waitlisted bookings (tracked, for updates).</summary>
    Task<IReadOnlyList<Booking>> GetActiveForEventAsync(Guid eventId, CancellationToken ct = default);
    /// <summary>All of a user's bookings with Event loaded, newest event first.</summary>
    Task<IReadOnlyList<Booking>> GetForUserAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<ParticipantDto>> GetParticipantsAsync(Guid eventId, CancellationToken ct = default);
    Task AddAsync(Booking booking, CancellationToken ct = default);
}

public interface INotificationRepository
{
    Task AddAsync(Notification notification, CancellationToken ct = default);
    Task<Notification?> GetAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int take, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    /// <exception cref="Exceptions.ConcurrencyException">Another request changed the same event.</exception>
    Task SaveChangesAsync(CancellationToken ct = default);
    /// <summary>Forget all tracked entities (used before retrying after a concurrency conflict).</summary>
    void DiscardChanges();
}

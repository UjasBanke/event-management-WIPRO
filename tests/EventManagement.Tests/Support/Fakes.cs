using System.Reflection;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Tests.Support;

/// <summary>Shared in-memory "database" used by the fake repositories.</summary>
public sealed class InMemoryStore
{
    public List<Event> Events { get; } = new();
    public List<Booking> Bookings { get; } = new();
    public List<Notification> Notifications { get; } = new();
    public Dictionary<Guid, (string Name, string Email, string Role)> Users { get; } = new();
}

public sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? UserId { get; set; }
    public string? Role { get; set; }
    public bool IsAuthenticated => UserId.HasValue;
    public bool IsInRole(string role) => Role == role;
}

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }
    public Task SaveChangesAsync(CancellationToken ct = default) { Saves++; return Task.CompletedTask; }
    public void DiscardChanges() { }
}

public sealed class FakeEventRepository : IEventRepository
{
    private readonly InMemoryStore _s;
    public FakeEventRepository(InMemoryStore s) => _s = s;

    private EventSummary Summarise(Event e) => new(e,
        _s.Bookings.Count(b => b.EventId == e.Id && b.Status == BookingStatus.Confirmed),
        _s.Bookings.Count(b => b.EventId == e.Id && b.Status == BookingStatus.Waitlisted),
        _s.Bookings.Count(b => b.EventId == e.Id && b.Status == BookingStatus.Cancelled),
        _s.Bookings.Count(b => b.EventId == e.Id && b.Attended));

    public Task<Event?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_s.Events.FirstOrDefault(e => e.Id == id));

    public Task<EventSummary?> GetSummaryAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_s.Events.Where(e => e.Id == id).Select(Summarise).FirstOrDefault());

    public Task<(IReadOnlyList<EventSummary> Items, int Total)> SearchAsync(EventQuery q, CancellationToken ct = default)
    {
        var query = _s.Events.AsEnumerable();
        if (q.PublishedOnly) query = query.Where(e => e.Status == EventStatus.Published);
        if (q.OrganiserId.HasValue) query = query.Where(e => e.OrganiserId == q.OrganiserId);
        if (q.Category.HasValue) query = query.Where(e => e.Category == q.Category);
        if (!string.IsNullOrWhiteSpace(q.Search))
            query = query.Where(e => e.Title.Contains(q.Search, StringComparison.OrdinalIgnoreCase));
        if (q.UpcomingOnly) query = query.Where(e => e.EndsAtUtc >= DateTime.UtcNow);
        var list = query.OrderBy(e => e.StartsAtUtc).ToList();
        IReadOnlyList<EventSummary> page = list.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).Select(Summarise).ToList();
        return Task.FromResult((page, list.Count));
    }

    public Task<IReadOnlyList<EventSummary>> ListSummariesAsync(Guid? organiserId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<EventSummary>>(
            _s.Events.Where(e => organiserId == null || e.OrganiserId == organiserId).Select(Summarise).ToList());

    public Task<IReadOnlyList<Event>> GetDueForReminderAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Event>>(_s.Events
            .Where(e => e.Status == EventStatus.Published && !e.ReminderSent && e.StartsAtUtc > fromUtc && e.StartsAtUtc <= toUtc)
            .ToList());

    public Task AddAsync(Event ev, CancellationToken ct = default) { _s.Events.Add(ev); return Task.CompletedTask; }
    public void Remove(Event ev) => _s.Events.Remove(ev);
}

public sealed class FakeBookingRepository : IBookingRepository
{
    private static readonly PropertyInfo EventProp = typeof(Booking).GetProperty(nameof(Booking.Event))!;
    private readonly InMemoryStore _s;
    public FakeBookingRepository(InMemoryStore s) => _s = s;

    private Booking WithEvent(Booking b)
    {
        EventProp.SetValue(b, _s.Events.FirstOrDefault(e => e.Id == b.EventId));
        return b;
    }

    private IEnumerable<Booking> Waitlist(Guid eventId) =>
        _s.Bookings.Where(b => b.EventId == eventId && b.Status == BookingStatus.Waitlisted).OrderBy(b => b.CreatedAtUtc);

    public Task<Booking?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_s.Bookings.Where(b => b.Id == id).Select(WithEvent).FirstOrDefault());

    public Task<Booking?> FindAsync(Guid eventId, Guid userId, CancellationToken ct = default) =>
        Task.FromResult(_s.Bookings.FirstOrDefault(b => b.EventId == eventId && b.UserId == userId));

    public Task<int> CountConfirmedAsync(Guid eventId, CancellationToken ct = default) =>
        Task.FromResult(_s.Bookings.Count(b => b.EventId == eventId && b.Status == BookingStatus.Confirmed));

    public Task<int> CountAllAsync(Guid eventId, CancellationToken ct = default) =>
        Task.FromResult(_s.Bookings.Count(b => b.EventId == eventId));

    public Task<IReadOnlyList<Booking>> GetWaitlistAsync(Guid eventId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Booking>>(Waitlist(eventId).Take(take).ToList());

    public Task<int> GetWaitlistPositionAsync(Booking booking, CancellationToken ct = default) =>
        Task.FromResult(Waitlist(booking.EventId).ToList().FindIndex(b => b.Id == booking.Id) + 1);

    public Task<IReadOnlyList<Booking>> GetActiveForEventAsync(Guid eventId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Booking>>(
            _s.Bookings.Where(b => b.EventId == eventId && b.Status != BookingStatus.Cancelled).ToList());

    public Task<IReadOnlyList<Booking>> GetForUserAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Booking>>(_s.Bookings.Where(b => b.UserId == userId).Select(WithEvent).ToList());

    public Task<IReadOnlyList<ParticipantDto>> GetParticipantsAsync(Guid eventId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ParticipantDto>>(_s.Bookings
            .Where(b => b.EventId == eventId)
            .OrderBy(b => b.CreatedAtUtc)
            .Select(b => new ParticipantDto(b.Id, b.UserId, _s.Users[b.UserId].Name, _s.Users[b.UserId].Email,
                b.Status.ToString(), b.CreatedAtUtc, b.Attended))
            .ToList());

    public Task AddAsync(Booking booking, CancellationToken ct = default) { _s.Bookings.Add(booking); return Task.CompletedTask; }
}

public sealed class FakeNotificationRepository : INotificationRepository
{
    private readonly InMemoryStore _s;
    public FakeNotificationRepository(InMemoryStore s) => _s = s;

    public Task AddAsync(Notification n, CancellationToken ct = default) { _s.Notifications.Add(n); return Task.CompletedTask; }
    public Task<Notification?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_s.Notifications.FirstOrDefault(n => n.Id == id));
    public Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Notification>>(
            _s.Notifications.Where(n => n.UserId == userId).OrderByDescending(n => n.CreatedAtUtc).Take(take).ToList());
}

public sealed class FakeUserAdminService : IUserAdminService
{
    private readonly InMemoryStore _s;
    public FakeUserAdminService(InMemoryStore s) => _s = s;

    public Task<IReadOnlyDictionary<string, int>> CountByRoleAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, int>>(
            _s.Users.Values.GroupBy(u => u.Role).ToDictionary(g => g.Key, g => g.Count()));

    public Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default) => throw new NotImplementedException();
    public Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<UserDto> ChangeRoleAsync(Guid userId, string role, Guid actingUserId, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<UserDto> SetActiveAsync(Guid userId, bool isActive, Guid actingUserId, CancellationToken ct = default) => throw new NotImplementedException();
}

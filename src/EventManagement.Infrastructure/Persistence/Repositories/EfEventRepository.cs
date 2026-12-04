using EventManagement.Application.Abstractions;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class EfEventRepository : IEventRepository
{
    private readonly AppDbContext _db;
    public EfEventRepository(AppDbContext db) => _db = db;

    private sealed class Row
    {
        public Event Event { get; set; } = null!;
        public int Confirmed { get; set; }
        public int Waitlisted { get; set; }
        public int Cancelled { get; set; }
        public int Attended { get; set; }
    }

    private static IQueryable<Row> Project(IQueryable<Event> query) =>
        query.Select(e => new Row
        {
            Event = e,
            Confirmed = e.Bookings.Count(b => b.Status == BookingStatus.Confirmed),
            Waitlisted = e.Bookings.Count(b => b.Status == BookingStatus.Waitlisted),
            Cancelled = e.Bookings.Count(b => b.Status == BookingStatus.Cancelled),
            Attended = e.Bookings.Count(b => b.Attended)
        });

    private static EventSummary ToSummary(Row r) => new(r.Event, r.Confirmed, r.Waitlisted, r.Cancelled, r.Attended);

    public Task<Event?> GetAsync(Guid id, CancellationToken ct = default) =>
        _db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<EventSummary?> GetSummaryAsync(Guid id, CancellationToken ct = default)
    {
        var row = await Project(_db.Events.AsNoTracking().Where(e => e.Id == id)).FirstOrDefaultAsync(ct);
        return row is null ? null : ToSummary(row);
    }

    public async Task<(IReadOnlyList<EventSummary> Items, int Total)> SearchAsync(EventQuery query, CancellationToken ct = default)
    {
        IQueryable<Event> q = _db.Events.AsNoTracking();

        if (query.PublishedOnly) q = q.Where(e => e.Status == EventStatus.Published);
        if (query.OrganiserId.HasValue) q = q.Where(e => e.OrganiserId == query.OrganiserId.Value);
        if (query.Category.HasValue) q = q.Where(e => e.Category == query.Category.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var text = query.Search;
            q = q.Where(e => e.Title.Contains(text) || e.Description.Contains(text) || e.Location.Contains(text));
        }
        if (query.UpcomingOnly)
        {
            var now = DateTime.UtcNow;
            q = q.Where(e => e.EndsAtUtc >= now);
        }

        var total = await q.CountAsync(ct);
        var rows = await Project(q.OrderBy(e => e.StartsAtUtc).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize))
            .ToListAsync(ct);
        return (rows.Select(ToSummary).ToList(), total);
    }

    public async Task<IReadOnlyList<EventSummary>> ListSummariesAsync(Guid? organiserId, CancellationToken ct = default)
    {
        IQueryable<Event> q = _db.Events.AsNoTracking();
        if (organiserId.HasValue) q = q.Where(e => e.OrganiserId == organiserId.Value);
        var rows = await Project(q).ToListAsync(ct);
        return rows.Select(ToSummary).ToList();
    }

    public async Task<IReadOnlyList<Event>> GetDueForReminderAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default) =>
        await _db.Events
            .Where(e => e.Status == EventStatus.Published && !e.ReminderSent && e.StartsAtUtc > fromUtc && e.StartsAtUtc <= toUtc)
            .ToListAsync(ct);

    public async Task AddAsync(Event ev, CancellationToken ct = default) => await _db.Events.AddAsync(ev, ct);

    public void Remove(Event ev) => _db.Events.Remove(ev);
}

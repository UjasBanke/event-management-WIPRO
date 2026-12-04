using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public sealed class EfBookingRepository : IBookingRepository
{
    private readonly AppDbContext _db;
    public EfBookingRepository(AppDbContext db) => _db = db;

    public Task<Booking?> GetAsync(Guid id, CancellationToken ct = default) =>
        _db.Bookings.Include(b => b.Event).FirstOrDefaultAsync(b => b.Id == id, ct);

    public Task<Booking?> FindAsync(Guid eventId, Guid userId, CancellationToken ct = default) =>
        _db.Bookings.FirstOrDefaultAsync(b => b.EventId == eventId && b.UserId == userId, ct);

    public Task<int> CountConfirmedAsync(Guid eventId, CancellationToken ct = default) =>
        _db.Bookings.CountAsync(b => b.EventId == eventId && b.Status == BookingStatus.Confirmed, ct);

    public Task<int> CountAllAsync(Guid eventId, CancellationToken ct = default) =>
        _db.Bookings.CountAsync(b => b.EventId == eventId, ct);

    public async Task<IReadOnlyList<Booking>> GetWaitlistAsync(Guid eventId, int take, CancellationToken ct = default) =>
        await _db.Bookings
            .Where(b => b.EventId == eventId && b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.CreatedAtUtc)
            .Take(take)
            .ToListAsync(ct);

    public async Task<int> GetWaitlistPositionAsync(Booking booking, CancellationToken ct = default)
    {
        var createdAt = booking.CreatedAtUtc;
        var ahead = await _db.Bookings.CountAsync(b =>
            b.EventId == booking.EventId && b.Status == BookingStatus.Waitlisted && b.CreatedAtUtc < createdAt, ct);
        return ahead + 1;
    }

    public async Task<IReadOnlyList<Booking>> GetActiveForEventAsync(Guid eventId, CancellationToken ct = default) =>
        await _db.Bookings
            .Where(b => b.EventId == eventId && b.Status != BookingStatus.Cancelled)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> GetForUserAsync(Guid userId, CancellationToken ct = default) =>
        await _db.Bookings.AsNoTracking()
            .Include(b => b.Event)
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.Event!.StartsAtUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ParticipantDto>> GetParticipantsAsync(Guid eventId, CancellationToken ct = default)
    {
        var rows = await (from b in _db.Bookings.AsNoTracking()
                          join u in _db.Users on b.UserId equals u.Id
                          where b.EventId == eventId
                          orderby b.CreatedAtUtc
                          select new { b.Id, UserId = u.Id, u.FullName, u.Email, b.Status, b.CreatedAtUtc, b.Attended })
            .ToListAsync(ct);

        return rows.Select(r => new ParticipantDto(r.Id, r.UserId, r.FullName, r.Email ?? string.Empty,
            r.Status.ToString(), r.CreatedAtUtc, r.Attended)).ToList();
    }

    public async Task AddAsync(Booking booking, CancellationToken ct = default) => await _db.Bookings.AddAsync(booking, ct);
}

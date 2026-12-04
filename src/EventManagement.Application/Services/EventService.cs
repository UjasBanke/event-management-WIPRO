using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public interface IEventService
{
    Task<PagedResult<EventDto>> SearchAsync(EventSearchRequest request, CancellationToken ct = default);
    Task<EventDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<EventDto> CreateAsync(EventRequest request, CancellationToken ct = default);
    Task<EventDto> UpdateAsync(Guid id, EventRequest request, CancellationToken ct = default);
    Task<EventDto> PublishAsync(Guid id, CancellationToken ct = default);
    Task<EventDto> CancelAsync(Guid id, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ParticipantDto>> GetParticipantsAsync(Guid id, CancellationToken ct = default);
}

public sealed class EventService : IEventService
{
    private readonly IEventRepository _events;
    private readonly IBookingRepository _bookings;
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _user;
    private readonly SeatAllocator _seats;

    public EventService(IEventRepository events, IBookingRepository bookings, INotificationRepository notifications,
                        IUnitOfWork uow, ICurrentUser user, SeatAllocator seats)
    {
        _events = events;
        _bookings = bookings;
        _notifications = notifications;
        _uow = uow;
        _user = user;
        _seats = seats;
    }

    public async Task<PagedResult<EventDto>> SearchAsync(EventSearchRequest request, CancellationToken ct = default)
    {
        Guid? organiserId = null;
        var publishedOnly = true;

        if (request.Manage)
        {
            if (_user.IsInRole(Roles.SuperAdmin)) publishedOnly = false;
            else if (_user.IsInRole(Roles.Organiser)) { publishedOnly = false; organiserId = _user.RequireUserId(); }
            else throw new ForbiddenException("Only organisers and administrators can manage events.");
        }

        EventCategory? category = Enum.TryParse<EventCategory>(request.Category, true, out var parsed) ? parsed : null;
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = new EventQuery(request.Search?.Trim(), category, request.Upcoming, organiserId, publishedOnly, page, pageSize);
        var (items, total) = await _events.SearchAsync(query, ct);
        var now = DateTime.UtcNow;
        return new PagedResult<EventDto>(items.Select(s => EventMapper.ToDto(s, now)).ToList(), total, page, pageSize);
    }

    public async Task<EventDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var summary = await _events.GetSummaryAsync(id, ct) ?? throw new NotFoundException("Event not found.");
        // Drafts are only visible to the people who manage them.
        if (summary.Event.Status == EventStatus.Draft && !Access.CanManage(_user, summary.Event))
            throw new NotFoundException("Event not found.");
        return EventMapper.ToDto(summary, DateTime.UtcNow);
    }

    public async Task<EventDto> CreateAsync(EventRequest request, CancellationToken ct = default)
    {
        Access.EnsureOrganiserOrAdmin(_user);
        if (request.StartsAtUtc.ToUniversalTime() <= DateTime.UtcNow)
            throw new DomainException("Start time must be in the future.");

        var ev = new Event(request.Title, request.Description, request.Category, request.Location,
                           request.StartsAtUtc.ToUniversalTime(), request.EndsAtUtc.ToUniversalTime(),
                           request.Capacity, _user.RequireUserId());
        await _events.AddAsync(ev, ct);
        await _uow.SaveChangesAsync(ct);
        return await GetAsync(ev.Id, ct);
    }

    public async Task<EventDto> UpdateAsync(Guid id, EventRequest request, CancellationToken ct = default)
    {
        await ConcurrencyRetry.RunAsync(_uow, async () =>
        {
            var ev = await _events.GetAsync(id, ct) ?? throw new NotFoundException("Event not found.");
            Access.EnsureCanManage(_user, ev);

            var confirmed = await _bookings.CountConfirmedAsync(id, ct);
            ev.Update(request.Title, request.Description, request.Category, request.Location,
                      request.StartsAtUtc.ToUniversalTime(), request.EndsAtUtc.ToUniversalTime(),
                      request.Capacity, confirmed);

            // More seats may mean people on the waitlist can now be confirmed.
            if (ev.Status == EventStatus.Published)
                await _seats.PromoteWaitlistAsync(ev, confirmed, ct);

            await _uow.SaveChangesAsync(ct);
            return true;
        });
        return await GetAsync(id, ct);
    }

    public async Task<EventDto> PublishAsync(Guid id, CancellationToken ct = default)
    {
        var ev = await _events.GetAsync(id, ct) ?? throw new NotFoundException("Event not found.");
        Access.EnsureCanManage(_user, ev);
        ev.Publish();
        await _uow.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<EventDto> CancelAsync(Guid id, CancellationToken ct = default)
    {
        await ConcurrencyRetry.RunAsync(_uow, async () =>
        {
            var ev = await _events.GetAsync(id, ct) ?? throw new NotFoundException("Event not found.");
            Access.EnsureCanManage(_user, ev);
            ev.Cancel();
            ev.Touch();

            foreach (var booking in await _bookings.GetActiveForEventAsync(id, ct))
            {
                await _notifications.AddAsync(new Notification(booking.UserId, "Event cancelled",
                    $"Unfortunately \"{ev.Title}\" has been cancelled by the organiser."), ct);
            }
            await _uow.SaveChangesAsync(ct);
            return true;
        });
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var ev = await _events.GetAsync(id, ct) ?? throw new NotFoundException("Event not found.");
        Access.EnsureCanManage(_user, ev);
        if (await _bookings.CountAllAsync(id, ct) > 0)
            throw new DomainException("This event already has bookings. Cancel it instead of deleting it.");
        _events.Remove(ev);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ParticipantDto>> GetParticipantsAsync(Guid id, CancellationToken ct = default)
    {
        var ev = await _events.GetAsync(id, ct) ?? throw new NotFoundException("Event not found.");
        Access.EnsureCanManage(_user, ev);
        return await _bookings.GetParticipantsAsync(id, ct);
    }
}

using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetMineAsync(CancellationToken ct = default);
    Task MarkReadAsync(Guid id, CancellationToken ct = default);
}

public sealed class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _user;

    public NotificationService(INotificationRepository notifications, IUnitOfWork uow, ICurrentUser user)
    {
        _notifications = notifications;
        _uow = uow;
        _user = user;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetMineAsync(CancellationToken ct = default)
    {
        var list = await _notifications.GetForUserAsync(_user.RequireUserId(), 50, ct);
        return list.Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.CreatedAtUtc, n.IsRead)).ToList();
    }

    public async Task MarkReadAsync(Guid id, CancellationToken ct = default)
    {
        var n = await _notifications.GetAsync(id, ct);
        if (n is null || n.UserId != _user.RequireUserId()) throw new NotFoundException("Notification not found.");
        n.MarkRead();
        await _uow.SaveChangesAsync(ct);
    }
}

public interface IReminderService
{
    /// <summary>Sends a reminder to confirmed participants of events starting within the next 24 hours.</summary>
    Task<int> SendDueRemindersAsync(CancellationToken ct = default);
}

public sealed class ReminderService : IReminderService
{
    private readonly IEventRepository _events;
    private readonly IBookingRepository _bookings;
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _uow;

    public ReminderService(IEventRepository events, IBookingRepository bookings,
                           INotificationRepository notifications, IUnitOfWork uow)
    {
        _events = events;
        _bookings = bookings;
        _notifications = notifications;
        _uow = uow;
    }

    public async Task<int> SendDueRemindersAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var due = await _events.GetDueForReminderAsync(now, now.AddHours(24), ct);
        var sent = 0;
        foreach (var ev in due)
        {
            var confirmed = (await _bookings.GetActiveForEventAsync(ev.Id, ct))
                .Where(b => b.Status == BookingStatus.Confirmed);
            foreach (var booking in confirmed)
            {
                await _notifications.AddAsync(new Notification(booking.UserId, "Event reminder",
                    $"\"{ev.Title}\" starts on {ev.StartsAtUtc:dd MMM yyyy HH:mm} UTC at {ev.Location}."), ct);
                sent++;
            }
            ev.MarkReminderSent();
        }
        if (due.Count > 0) await _uow.SaveChangesAsync(ct);
        return sent;
    }
}

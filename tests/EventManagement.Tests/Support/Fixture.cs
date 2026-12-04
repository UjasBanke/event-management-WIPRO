using System.Reflection;
using EventManagement.Application.Dtos;
using EventManagement.Application.Services;
using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Tests.Support;

/// <summary>Wires the real application services to in-memory fakes.</summary>
public sealed class Fixture
{
    public InMemoryStore Store { get; } = new();
    public FakeCurrentUser User { get; } = new();
    public FakeUnitOfWork Uow { get; } = new();
    public IEventService Events { get; }
    public IBookingService Bookings { get; }
    public IReportService Reports { get; }
    public INotificationService Notifications { get; }
    public IReminderService Reminders { get; }

    public Fixture()
    {
        var events = new FakeEventRepository(Store);
        var bookings = new FakeBookingRepository(Store);
        var notes = new FakeNotificationRepository(Store);
        var seats = new SeatAllocator(bookings, notes);
        Events = new EventService(events, bookings, notes, Uow, User, seats);
        Bookings = new BookingService(events, bookings, notes, Uow, User, seats);
        Reports = new ReportService(events, bookings, new FakeUserAdminService(Store), User);
        Notifications = new NotificationService(notes, Uow, User);
        Reminders = new ReminderService(events, bookings, notes, Uow);
    }

    public Guid NewUser(string name, string role)
    {
        var id = Guid.NewGuid();
        Store.Users[id] = (name, name.ToLowerInvariant() + "@test.com", role);
        return id;
    }

    public void SignIn(Guid userId, string role)
    {
        User.UserId = userId;
        User.Role = role;
    }

    public static EventRequest NewEventRequest(int capacity = 2, int startsInDays = 7, string title = "Cloud Workshop") =>
        new(title, "A hands-on session", EventCategory.Workshop, "Hyderabad",
            DateTime.UtcNow.AddDays(startsInDays), DateTime.UtcNow.AddDays(startsInDays).AddHours(3), capacity);

    public async Task<EventDto> CreateDraftAsync(Guid organiserId, int capacity = 2, int startsInDays = 7, string title = "Cloud Workshop")
    {
        SignIn(organiserId, Roles.Organiser);
        return await Events.CreateAsync(NewEventRequest(capacity, startsInDays, title));
    }

    public async Task<EventDto> CreatePublishedAsync(Guid organiserId, int capacity = 2, int startsInDays = 7, string title = "Cloud Workshop")
    {
        var draft = await CreateDraftAsync(organiserId, capacity, startsInDays, title);
        return await Events.PublishAsync(draft.Id);
    }

    public async Task<BookingDto> BookAsync(Guid userId, Guid eventId)
    {
        SignIn(userId, Roles.Participant);
        return await Bookings.BookAsync(eventId);
    }

    /// <summary>Moves an event's start time (e.g. into the past) without going through validation.</summary>
    public void ForceStart(Guid eventId, DateTime startsAtUtc)
    {
        var ev = Store.Events.Single(e => e.Id == eventId);
        typeof(EventManagement.Domain.Entities.Event)
            .GetProperty(nameof(EventManagement.Domain.Entities.Event.StartsAtUtc))!
            .SetValue(ev, startsAtUtc);
    }
}

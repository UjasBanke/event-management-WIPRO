using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;
using EventManagement.Tests.Support;

namespace EventManagement.Tests.Application;

public class BookingServiceTests
{
    [Fact]
    public async Task Seats_are_confirmed_until_capacity_then_people_are_waitlisted()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser), capacity: 2);

        var b1 = await f.BookAsync(f.NewUser("A", Roles.Participant), ev.Id);
        var b2 = await f.BookAsync(f.NewUser("B", Roles.Participant), ev.Id);
        var b3 = await f.BookAsync(f.NewUser("C", Roles.Participant), ev.Id);
        var b4 = await f.BookAsync(f.NewUser("D", Roles.Participant), ev.Id);

        Assert.Equal("Confirmed", b1.Status);
        Assert.Equal("Confirmed", b2.Status);
        Assert.Equal("Waitlisted", b3.Status);
        Assert.Equal(1, b3.WaitlistPosition);
        Assert.Equal(2, b4.WaitlistPosition);

        var dto = await f.Events.GetAsync(ev.Id);
        Assert.Equal(2, dto.ConfirmedCount);
        Assert.Equal(2, dto.WaitlistCount);
        Assert.Equal(0, dto.SeatsLeft);
    }

    [Fact]
    public async Task Booking_the_same_event_twice_is_a_conflict()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser));
        var pat = f.NewUser("Pat", Roles.Participant);
        await f.BookAsync(pat, ev.Id);
        await Assert.ThrowsAsync<ConflictException>(() => f.BookAsync(pat, ev.Id));
        Assert.Single(f.Store.Bookings);
    }

    [Fact]
    public async Task Anonymous_users_cannot_book()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser));
        f.User.UserId = null;
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => f.Bookings.BookAsync(ev.Id));
    }

    [Fact]
    public async Task Draft_cancelled_and_started_events_cannot_be_booked()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var pat = f.NewUser("Pat", Roles.Participant);

        var draft = await f.CreateDraftAsync(org, title: "Draft");
        await Assert.ThrowsAsync<DomainException>(() => f.BookAsync(pat, draft.Id));

        var cancelled = await f.CreatePublishedAsync(org, title: "Cancelled");
        f.SignIn(org, Roles.Organiser);
        await f.Events.CancelAsync(cancelled.Id);
        await Assert.ThrowsAsync<DomainException>(() => f.BookAsync(pat, cancelled.Id));

        var started = await f.CreatePublishedAsync(org, title: "Started");
        f.ForceStart(started.Id, DateTime.UtcNow.AddHours(-1));
        await Assert.ThrowsAsync<DomainException>(() => f.BookAsync(pat, started.Id));

        await Assert.ThrowsAsync<NotFoundException>(() => f.BookAsync(pat, Guid.NewGuid()));
    }

    [Fact]
    public async Task Cancelling_a_confirmed_booking_promotes_the_first_waitlisted_person()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser), capacity: 1);
        var a = f.NewUser("A", Roles.Participant);
        var b = f.NewUser("B", Roles.Participant);
        var c = f.NewUser("C", Roles.Participant);
        var ba = await f.BookAsync(a, ev.Id);
        await f.BookAsync(b, ev.Id);
        await f.BookAsync(c, ev.Id);

        f.SignIn(a, Roles.Participant);
        var cancelled = await f.Bookings.CancelAsync(ba.Id);

        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal(BookingStatus.Confirmed, f.Store.Bookings.Single(x => x.UserId == b).Status);
        Assert.Equal(BookingStatus.Waitlisted, f.Store.Bookings.Single(x => x.UserId == c).Status);
        Assert.True(f.Store.Notifications.Any(n => n.UserId == b && n.Title == "You got a seat!"));

        var dto = await f.Events.GetAsync(ev.Id);
        Assert.Equal(1, dto.ConfirmedCount);   // never above capacity
    }

    [Fact]
    public async Task Cancelling_a_waitlisted_booking_does_not_free_a_seat()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser), capacity: 1);
        await f.BookAsync(f.NewUser("A", Roles.Participant), ev.Id);
        var b = f.NewUser("B", Roles.Participant);
        var c = f.NewUser("C", Roles.Participant);
        var bb = await f.BookAsync(b, ev.Id);
        await f.BookAsync(c, ev.Id);

        f.SignIn(b, Roles.Participant);
        await f.Bookings.CancelAsync(bb.Id);

        Assert.Equal(BookingStatus.Waitlisted, f.Store.Bookings.Single(x => x.UserId == c).Status);
        Assert.Equal(1, (await f.Events.GetAsync(ev.Id)).ConfirmedCount);
    }

    [Fact]
    public async Task Rebooking_after_cancelling_reuses_the_row_and_goes_to_the_back_of_the_waitlist()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser), capacity: 1);
        await f.BookAsync(f.NewUser("A", Roles.Participant), ev.Id);
        var b = f.NewUser("B", Roles.Participant);
        var c = f.NewUser("C", Roles.Participant);
        var bb = await f.BookAsync(b, ev.Id);
        await f.BookAsync(c, ev.Id);

        f.SignIn(b, Roles.Participant);
        await f.Bookings.CancelAsync(bb.Id);
        var again = await f.BookAsync(b, ev.Id);

        Assert.Equal(3, f.Store.Bookings.Count);          // no duplicate row
        Assert.Equal("Waitlisted", again.Status);
        Assert.Equal(2, again.WaitlistPosition);          // C is now ahead of B
    }

    [Fact]
    public async Task Participants_cannot_cancel_after_the_event_started()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser));
        var pat = f.NewUser("Pat", Roles.Participant);
        var booking = await f.BookAsync(pat, ev.Id);
        f.ForceStart(ev.Id, DateTime.UtcNow.AddMinutes(-5));

        await Assert.ThrowsAsync<DomainException>(() => f.Bookings.CancelAsync(booking.Id));
    }

    [Fact]
    public async Task Only_the_owner_the_organiser_or_an_admin_can_cancel_a_booking()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var ev = await f.CreatePublishedAsync(org, capacity: 5);
        var booking = await f.BookAsync(f.NewUser("Pat", Roles.Participant), ev.Id);

        f.SignIn(f.NewUser("Mallory", Roles.Participant), Roles.Participant);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Bookings.CancelAsync(booking.Id));

        f.SignIn(f.NewUser("OtherOrg", Roles.Organiser), Roles.Organiser);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Bookings.CancelAsync(booking.Id));

        f.SignIn(org, Roles.Organiser);
        var result = await f.Bookings.CancelAsync(booking.Id);
        Assert.Equal("Cancelled", result.Status);
    }

    [Fact]
    public async Task Booking_history_lists_all_bookings_with_waitlist_position()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var e1 = await f.CreatePublishedAsync(org, capacity: 1, title: "One");
        var e2 = await f.CreatePublishedAsync(org, capacity: 5, title: "Two");
        await f.BookAsync(f.NewUser("A", Roles.Participant), e1.Id);
        var pat = f.NewUser("Pat", Roles.Participant);
        await f.BookAsync(pat, e1.Id);
        await f.BookAsync(pat, e2.Id);

        f.SignIn(pat, Roles.Participant);
        var mine = await f.Bookings.GetMineAsync();
        Assert.Equal(2, mine.Count);
        Assert.Equal(1, mine.Single(m => m.EventTitle == "One").WaitlistPosition);
        Assert.Equal("Confirmed", mine.Single(m => m.EventTitle == "Two").Status);
    }

    [Fact]
    public async Task Attendance_can_be_marked_by_the_organiser_for_confirmed_bookings_only()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var ev = await f.CreatePublishedAsync(org, capacity: 1);
        var confirmed = await f.BookAsync(f.NewUser("A", Roles.Participant), ev.Id);
        var waitlisted = await f.BookAsync(f.NewUser("B", Roles.Participant), ev.Id);

        f.SignIn(f.NewUser("Pat", Roles.Participant), Roles.Participant);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Bookings.SetAttendanceAsync(confirmed.Id, true));

        f.SignIn(org, Roles.Organiser);
        await f.Bookings.SetAttendanceAsync(confirmed.Id, true);
        Assert.True(f.Store.Bookings.Single(b => b.Id == confirmed.Id).Attended);
        await Assert.ThrowsAsync<DomainException>(() => f.Bookings.SetAttendanceAsync(waitlisted.Id, true));
    }
}

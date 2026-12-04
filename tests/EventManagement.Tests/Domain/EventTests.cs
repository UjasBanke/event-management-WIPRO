using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Tests.Domain;

public class EventTests
{
    private static Event NewEvent(int capacity = 10) => new("Hackathon", "desc", EventCategory.Hackathon, "Pune",
        DateTime.UtcNow.AddDays(5), DateTime.UtcNow.AddDays(5).AddHours(8), capacity, Guid.NewGuid());

    [Fact]
    public void New_event_starts_as_draft_with_trimmed_title()
    {
        var ev = new Event("  Hackathon  ", "d", EventCategory.Hackathon, "Pune",
            DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), 5, Guid.NewGuid());
        Assert.Equal(EventStatus.Draft, ev.Status);
        Assert.Equal("Hackathon", ev.Title);
    }

    [Fact]
    public void End_before_start_is_rejected() =>
        Assert.Throws<DomainException>(() => new Event("X1", "d", EventCategory.Webinar, "Online",
            DateTime.UtcNow.AddDays(2), DateTime.UtcNow.AddDays(1), 5, Guid.NewGuid()));

    [Fact]
    public void Capacity_must_be_positive() =>
        Assert.Throws<DomainException>(() => NewEvent(0));

    [Fact]
    public void Capacity_cannot_drop_below_confirmed_bookings()
    {
        var ev = NewEvent(10);
        Assert.Throws<DomainException>(() =>
            ev.Update(ev.Title, ev.Description, ev.Category, ev.Location, ev.StartsAtUtc, ev.EndsAtUtc, 3, currentConfirmed: 4));
    }

    [Fact]
    public void Publish_only_works_from_draft()
    {
        var ev = NewEvent();
        ev.Publish();
        Assert.Equal(EventStatus.Published, ev.Status);
        Assert.Throws<DomainException>(() => ev.Publish());
    }

    [Fact]
    public void Cancelled_event_cannot_be_edited_or_cancelled_again()
    {
        var ev = NewEvent();
        ev.Cancel();
        Assert.Throws<DomainException>(() => ev.Cancel());
        Assert.Throws<DomainException>(() =>
            ev.Update("New title", "d", ev.Category, ev.Location, ev.StartsAtUtc, ev.EndsAtUtc, 5, 0));
    }

    [Fact]
    public void Published_event_that_ended_is_reported_as_completed()
    {
        var ev = NewEvent();
        ev.Publish();
        Assert.Equal(EventStatus.Completed, ev.GetEffectiveStatus(DateTime.UtcNow.AddDays(30)));
        Assert.False(ev.IsOpenForBooking(DateTime.UtcNow.AddDays(30)));
        Assert.True(ev.IsOpenForBooking(DateTime.UtcNow));
    }

    [Fact]
    public void Booking_state_transitions_are_guarded()
    {
        var b = new Booking(Guid.NewGuid(), Guid.NewGuid(), BookingStatus.Waitlisted);
        Assert.Throws<DomainException>(() => b.MarkAttendance(true));   // not confirmed yet
        b.PromoteFromWaitlist();
        Assert.Equal(BookingStatus.Confirmed, b.Status);
        b.MarkAttendance(true);
        Assert.True(b.Attended);
        b.Cancel();
        Assert.False(b.Attended);
        Assert.Throws<DomainException>(() => b.Cancel());
        b.Reactivate(BookingStatus.Confirmed);
        Assert.Equal(BookingStatus.Confirmed, b.Status);
    }
}

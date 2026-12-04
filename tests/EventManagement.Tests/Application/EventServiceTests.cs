using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using EventManagement.Tests.Support;

namespace EventManagement.Tests.Application;

public class EventServiceTests
{
    [Fact]
    public async Task Organiser_can_create_event_as_draft()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var ev = await f.CreateDraftAsync(org);
        Assert.Equal("Draft", ev.Status);
        Assert.Equal(org, ev.OrganiserId);
    }

    [Fact]
    public async Task Participant_cannot_create_events()
    {
        var f = new Fixture();
        f.SignIn(f.NewUser("Pat", Roles.Participant), Roles.Participant);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Events.CreateAsync(Fixture.NewEventRequest()));
    }

    [Fact]
    public async Task Event_cannot_start_in_the_past()
    {
        var f = new Fixture();
        f.SignIn(f.NewUser("Olivia", Roles.Organiser), Roles.Organiser);
        await Assert.ThrowsAsync<DomainException>(() => f.Events.CreateAsync(Fixture.NewEventRequest(startsInDays: -1)));
    }

    [Fact]
    public async Task Organiser_cannot_edit_someone_elses_event_but_admin_can()
    {
        var f = new Fixture();
        var owner = f.NewUser("Olivia", Roles.Organiser);
        var other = f.NewUser("Omar", Roles.Organiser);
        var admin = f.NewUser("Ada", Roles.SuperAdmin);
        var ev = await f.CreateDraftAsync(owner);

        f.SignIn(other, Roles.Organiser);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Events.UpdateAsync(ev.Id, Fixture.NewEventRequest(title: "Hijacked")));

        f.SignIn(admin, Roles.SuperAdmin);
        var updated = await f.Events.UpdateAsync(ev.Id, Fixture.NewEventRequest(title: "Renamed by admin"));
        Assert.Equal("Renamed by admin", updated.Title);
    }

    [Fact]
    public async Task Drafts_are_hidden_from_participants_and_the_public_list()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var draft = await f.CreateDraftAsync(org, title: "Secret draft");
        await f.CreatePublishedAsync(org, title: "Public one");

        f.SignIn(f.NewUser("Pat", Roles.Participant), Roles.Participant);
        var list = await f.Events.SearchAsync(new EventSearchRequest());
        Assert.Single(list.Items);
        Assert.Equal("Public one", list.Items[0].Title);
        await Assert.ThrowsAsync<NotFoundException>(() => f.Events.GetAsync(draft.Id));
    }

    [Fact]
    public async Task Manage_list_shows_only_own_events_for_organiser_and_everything_for_admin()
    {
        var f = new Fixture();
        var o1 = f.NewUser("Olivia", Roles.Organiser);
        var o2 = f.NewUser("Omar", Roles.Organiser);
        await f.CreateDraftAsync(o1, title: "Mine");
        await f.CreatePublishedAsync(o2, title: "Theirs");

        f.SignIn(o1, Roles.Organiser);
        var mine = await f.Events.SearchAsync(new EventSearchRequest(Manage: true));
        Assert.Single(mine.Items);

        f.SignIn(f.NewUser("Ada", Roles.SuperAdmin), Roles.SuperAdmin);
        var all = await f.Events.SearchAsync(new EventSearchRequest(Manage: true));
        Assert.Equal(2, all.Total);

        f.SignIn(f.NewUser("Pat", Roles.Participant), Roles.Participant);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Events.SearchAsync(new EventSearchRequest(Manage: true)));
    }

    [Fact]
    public async Task Search_filters_by_text_and_category()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        await f.CreatePublishedAsync(org, title: "Azure Bootcamp");
        await f.CreatePublishedAsync(org, title: "Python Basics");
        f.User.UserId = null;

        var byText = await f.Events.SearchAsync(new EventSearchRequest(Search: "azure"));
        Assert.Single(byText.Items);
        var byCategory = await f.Events.SearchAsync(new EventSearchRequest(Category: "Webinar"));
        Assert.Equal(0, byCategory.Total);
    }

    [Fact]
    public async Task Raising_capacity_promotes_waitlisted_people()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var ev = await f.CreatePublishedAsync(org, capacity: 1);
        await f.BookAsync(f.NewUser("A", Roles.Participant), ev.Id);
        var waitlisted = f.NewUser("B", Roles.Participant);
        var b = await f.BookAsync(waitlisted, ev.Id);
        Assert.Equal("Waitlisted", b.Status);

        f.SignIn(org, Roles.Organiser);
        var updated = await f.Events.UpdateAsync(ev.Id, Fixture.NewEventRequest(capacity: 2));
        Assert.Equal(2, updated.ConfirmedCount);
        Assert.Equal(0, updated.WaitlistCount);
        Assert.True(f.Store.Notifications.Any(n => n.UserId == waitlisted && n.Title == "You got a seat!"));
    }

    [Fact]
    public async Task Capacity_cannot_be_reduced_below_confirmed_bookings()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var ev = await f.CreatePublishedAsync(org, capacity: 3);
        await f.BookAsync(f.NewUser("A", Roles.Participant), ev.Id);
        await f.BookAsync(f.NewUser("B", Roles.Participant), ev.Id);

        f.SignIn(org, Roles.Organiser);
        await Assert.ThrowsAsync<DomainException>(() => f.Events.UpdateAsync(ev.Id, Fixture.NewEventRequest(capacity: 1)));
    }

    [Fact]
    public async Task Cancelling_an_event_notifies_everyone_who_booked()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var ev = await f.CreatePublishedAsync(org, capacity: 1);
        var a = f.NewUser("A", Roles.Participant);
        var b = f.NewUser("B", Roles.Participant);
        await f.BookAsync(a, ev.Id);
        await f.BookAsync(b, ev.Id);

        f.SignIn(org, Roles.Organiser);
        var cancelled = await f.Events.CancelAsync(ev.Id);

        Assert.Equal("Cancelled", cancelled.Status);
        Assert.False(cancelled.IsOpenForBooking);
        Assert.True(f.Store.Notifications.Any(n => n.UserId == a && n.Title == "Event cancelled"));
        Assert.True(f.Store.Notifications.Any(n => n.UserId == b && n.Title == "Event cancelled"));
    }

    [Fact]
    public async Task Events_with_bookings_cannot_be_deleted_but_empty_ones_can()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var booked = await f.CreatePublishedAsync(org, title: "Booked");
        var empty = await f.CreateDraftAsync(org, title: "Empty");
        await f.BookAsync(f.NewUser("A", Roles.Participant), booked.Id);

        f.SignIn(org, Roles.Organiser);
        await Assert.ThrowsAsync<DomainException>(() => f.Events.DeleteAsync(booked.Id));
        await f.Events.DeleteAsync(empty.Id);
        Assert.Single(f.Store.Events);
    }

    [Fact]
    public async Task Participants_list_is_only_for_the_event_owner()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var ev = await f.CreatePublishedAsync(org);
        var pat = f.NewUser("Pat", Roles.Participant);
        await f.BookAsync(pat, ev.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => f.Events.GetParticipantsAsync(ev.Id));

        f.SignIn(org, Roles.Organiser);
        var list = await f.Events.GetParticipantsAsync(ev.Id);
        Assert.Single(list);
        Assert.Equal("Pat", list[0].FullName);
    }
}

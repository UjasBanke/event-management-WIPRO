using EventManagement.Application.Exceptions;
using EventManagement.Application.Services;
using EventManagement.Domain.Common;
using EventManagement.Tests.Support;

namespace EventManagement.Tests.Application;

public class ReportAndNotificationTests
{
    private static async Task<(Fixture f, Guid org1, Guid org2)> SeedAsync()
    {
        var f = new Fixture();
        var org1 = f.NewUser("Olivia", Roles.Organiser);
        var org2 = f.NewUser("Omar", Roles.Organiser);
        f.NewUser("Ada", Roles.SuperAdmin);

        var e1 = await f.CreatePublishedAsync(org1, capacity: 2, title: "Olivia full");
        await f.CreateDraftAsync(org1, title: "Olivia draft");
        var e2 = await f.CreatePublishedAsync(org2, capacity: 10, title: "Omar open");

        var a = await f.BookAsync(f.NewUser("A", Roles.Participant), e1.Id);
        await f.BookAsync(f.NewUser("B", Roles.Participant), e1.Id);
        await f.BookAsync(f.NewUser("C", Roles.Participant), e1.Id);   // waitlisted
        await f.BookAsync(f.NewUser("D", Roles.Participant), e2.Id);

        var cancelMe = f.NewUser("E", Roles.Participant);
        var be = await f.BookAsync(cancelMe, e2.Id);
        f.SignIn(cancelMe, Roles.Participant);
        await f.Bookings.CancelAsync(be.Id);

        f.SignIn(org1, Roles.Organiser);
        await f.Bookings.SetAttendanceAsync(a.Id, true);
        return (f, org1, org2);
    }

    [Fact]
    public async Task Organiser_dashboard_only_counts_their_own_events()
    {
        var (f, org1, _) = await SeedAsync();
        f.SignIn(org1, Roles.Organiser);

        var d = await f.Reports.GetDashboardAsync();

        Assert.Equal(2, d.TotalEvents);
        Assert.Equal(1, d.DraftEvents);
        Assert.Equal(1, d.PublishedEvents);
        Assert.Equal(2, d.ConfirmedBookings);
        Assert.Equal(1, d.WaitlistedBookings);
        Assert.Equal(100.0, d.AverageFillPercent);
        Assert.Null(d.UsersByRole);
        Assert.Equal(1, d.TopEvents[0].Attended);
    }

    [Fact]
    public async Task Admin_dashboard_covers_all_events_and_includes_user_counts()
    {
        var (f, _, _) = await SeedAsync();
        f.SignIn(f.NewUser("Ada2", Roles.SuperAdmin), Roles.SuperAdmin);

        var d = await f.Reports.GetDashboardAsync();

        Assert.Equal(3, d.TotalEvents);
        Assert.Equal(3, d.ConfirmedBookings);    // A, B, D
        Assert.Equal(1, d.CancelledBookings);    // E
        Assert.Equal(5, d.TotalBookings);
        Assert.NotNull(d.UsersByRole);
        Assert.Equal(5, d.UsersByRole![Roles.Participant]);
    }

    [Fact]
    public async Task Participants_cannot_open_the_dashboard()
    {
        var (f, _, _) = await SeedAsync();
        f.SignIn(f.NewUser("Pat", Roles.Participant), Roles.Participant);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Reports.GetDashboardAsync());
    }

    [Fact]
    public async Task Attendance_report_computes_the_rate_and_is_owner_only()
    {
        var (f, org1, org2) = await SeedAsync();
        var eventId = f.Store.Events.Single(e => e.Title == "Olivia full").Id;

        f.SignIn(org2, Roles.Organiser);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Reports.GetAttendanceAsync(eventId));

        f.SignIn(org1, Roles.Organiser);
        var report = await f.Reports.GetAttendanceAsync(eventId);
        Assert.Equal(2, report.Confirmed);
        Assert.Equal(1, report.Attended);
        Assert.Equal(50.0, report.AttendanceRate);
        Assert.Equal(3, report.Participants.Count);
    }

    [Fact]
    public void Csv_cells_are_quoted_and_formula_injection_is_neutralised()
    {
        Assert.Equal("plain", ReportService.Csv("plain"));
        Assert.Equal("\"Doe, John\"", ReportService.Csv("Doe, John"));
        Assert.Equal("\"say \"\"hi\"\"\"", ReportService.Csv("say \"hi\""));
        Assert.Equal("'=SUM(A1:A9)", ReportService.Csv("=SUM(A1:A9)"));
    }

    [Fact]
    public async Task Attendance_csv_has_a_header_and_one_row_per_booking()
    {
        var (f, org1, _) = await SeedAsync();
        var eventId = f.Store.Events.Single(e => e.Title == "Olivia full").Id;
        f.SignIn(org1, Roles.Organiser);

        var csv = await f.Reports.GetAttendanceCsvAsync(eventId);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Name,Email,Status,BookedAtUtc,Attended", lines[0].Trim());
        Assert.Equal(4, lines.Length);
    }

    [Fact]
    public async Task Notifications_are_private_to_each_user_and_can_be_marked_read()
    {
        var f = new Fixture();
        var ev = await f.CreatePublishedAsync(f.NewUser("Olivia", Roles.Organiser));
        var pat = f.NewUser("Pat", Roles.Participant);
        await f.BookAsync(pat, ev.Id);

        f.SignIn(pat, Roles.Participant);
        var mine = await f.Notifications.GetMineAsync();
        Assert.Single(mine);
        Assert.Equal("Booking confirmed", mine[0].Title);
        Assert.False(mine[0].IsRead);

        f.SignIn(f.NewUser("Mallory", Roles.Participant), Roles.Participant);
        Assert.Empty(await f.Notifications.GetMineAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => f.Notifications.MarkReadAsync(mine[0].Id));

        f.SignIn(pat, Roles.Participant);
        await f.Notifications.MarkReadAsync(mine[0].Id);
        Assert.True((await f.Notifications.GetMineAsync())[0].IsRead);
    }

    [Fact]
    public async Task Reminders_go_to_confirmed_participants_of_events_starting_within_24_hours_exactly_once()
    {
        var f = new Fixture();
        var org = f.NewUser("Olivia", Roles.Organiser);
        var soon = await f.CreatePublishedAsync(org, capacity: 1, startsInDays: 1, title: "Soon");
        await f.CreatePublishedAsync(org, startsInDays: 10, title: "Later");
        var confirmed = f.NewUser("A", Roles.Participant);
        await f.BookAsync(confirmed, soon.Id);
        await f.BookAsync(f.NewUser("B", Roles.Participant), soon.Id);   // waitlisted: no reminder
        f.ForceStart(soon.Id, DateTime.UtcNow.AddHours(5));

        Assert.Equal(1, await f.Reminders.SendDueRemindersAsync());
        Assert.Equal(0, await f.Reminders.SendDueRemindersAsync());
        Assert.True(f.Store.Notifications.Any(n => n.UserId == confirmed && n.Title == "Event reminder"));
    }
}

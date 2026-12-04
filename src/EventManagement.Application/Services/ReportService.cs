using System.Globalization;
using System.Text;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public interface IReportService
{
    Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default);
    Task<AttendanceReportDto> GetAttendanceAsync(Guid eventId, CancellationToken ct = default);
    Task<string> GetAttendanceCsvAsync(Guid eventId, CancellationToken ct = default);
}

public sealed class ReportService : IReportService
{
    private readonly IEventRepository _events;
    private readonly IBookingRepository _bookings;
    private readonly IUserAdminService _users;
    private readonly ICurrentUser _user;

    public ReportService(IEventRepository events, IBookingRepository bookings, IUserAdminService users, ICurrentUser user)
    {
        _events = events;
        _bookings = bookings;
        _users = users;
        _user = user;
    }

    public async Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        Access.EnsureOrganiserOrAdmin(_user);
        var isAdmin = _user.IsInRole(Roles.SuperAdmin);
        var now = DateTime.UtcNow;

        // Super Admin sees everything, an organiser sees only their own events.
        var summaries = await _events.ListSummariesAsync(isAdmin ? null : _user.RequireUserId(), ct);

        var live = summaries.Where(s => s.Event.Status is EventStatus.Published).ToList();
        var fillable = summaries.Where(s => s.Event.Status == EventStatus.Published).ToList();
        var avgFill = fillable.Count == 0 ? 0 : Math.Round(fillable.Average(s => Fill(s)), 1);

        var byCategory = summaries
            .GroupBy(s => s.Event.Category)
            .Select(g => new CategoryStat(g.Key.ToString(), g.Count(), g.Sum(s => s.Confirmed)))
            .OrderByDescending(c => c.Events)
            .ToList();

        var top = summaries
            .Where(s => s.Event.Status != EventStatus.Draft)
            .OrderByDescending(s => s.Confirmed).ThenBy(s => s.Event.StartsAtUtc)
            .Take(5)
            .Select(ToStat(now))
            .ToList();

        return new DashboardDto(
            TotalEvents: summaries.Count,
            DraftEvents: summaries.Count(s => s.Event.Status == EventStatus.Draft),
            PublishedEvents: live.Count,
            CancelledEvents: summaries.Count(s => s.Event.Status == EventStatus.Cancelled),
            UpcomingEvents: live.Count(s => s.Event.StartsAtUtc > now),
            TotalBookings: summaries.Sum(s => s.Confirmed + s.Waitlisted + s.Cancelled),
            ConfirmedBookings: summaries.Sum(s => s.Confirmed),
            WaitlistedBookings: summaries.Sum(s => s.Waitlisted),
            CancelledBookings: summaries.Sum(s => s.Cancelled),
            AverageFillPercent: avgFill,
            ByCategory: byCategory,
            TopEvents: top,
            UsersByRole: isAdmin ? await _users.CountByRoleAsync(ct) : null);
    }

    public async Task<AttendanceReportDto> GetAttendanceAsync(Guid eventId, CancellationToken ct = default)
    {
        var ev = await _events.GetAsync(eventId, ct) ?? throw new NotFoundException("Event not found.");
        Access.EnsureCanManage(_user, ev);

        var participants = await _bookings.GetParticipantsAsync(eventId, ct);
        var confirmed = participants.Count(p => p.Status == BookingStatus.Confirmed.ToString());
        var attended = participants.Count(p => p.Attended);
        var rate = confirmed == 0 ? 0 : Math.Round(attended * 100.0 / confirmed, 1);
        return new AttendanceReportDto(ev.Id, ev.Title, ev.Capacity, confirmed, attended, rate, participants);
    }

    public async Task<string> GetAttendanceCsvAsync(Guid eventId, CancellationToken ct = default)
    {
        var report = await GetAttendanceAsync(eventId, ct);
        var sb = new StringBuilder();
        sb.AppendLine("Name,Email,Status,BookedAtUtc,Attended");
        foreach (var p in report.Participants)
        {
            sb.AppendLine(string.Join(",",
                Csv(p.FullName), Csv(p.Email), Csv(p.Status),
                Csv(p.BookedAtUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                p.Attended ? "Yes" : "No"));
        }
        return sb.ToString();
    }

    private static double Fill(EventSummary s) => s.Event.Capacity == 0 ? 0 : s.Confirmed * 100.0 / s.Event.Capacity;

    private static Func<EventSummary, EventStat> ToStat(DateTime now) => s => new EventStat(
        s.Event.Id, s.Event.Title, s.Event.GetEffectiveStatus(now).ToString(), s.Event.StartsAtUtc,
        s.Event.Capacity, s.Confirmed, s.Waitlisted, s.Attended, Math.Round(Fill(s), 1));

    /// <summary>Quotes a CSV cell and neutralises spreadsheet formula injection (=, +, -, @).</summary>
    public static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}

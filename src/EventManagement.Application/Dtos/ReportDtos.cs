namespace EventManagement.Application.Dtos;

public sealed record CategoryStat(string Category, int Events, int Confirmed);

public sealed record EventStat(
    Guid EventId, string Title, string Status, DateTime StartsAtUtc, int Capacity,
    int Confirmed, int Waitlisted, int Attended, double FillPercent);

public sealed record DashboardDto(
    int TotalEvents, int DraftEvents, int PublishedEvents, int CancelledEvents, int UpcomingEvents,
    int TotalBookings, int ConfirmedBookings, int WaitlistedBookings, int CancelledBookings,
    double AverageFillPercent,
    IReadOnlyList<CategoryStat> ByCategory,
    IReadOnlyList<EventStat> TopEvents,
    IReadOnlyDictionary<string, int>? UsersByRole);

public sealed record AttendanceReportDto(
    Guid EventId, string Title, int Capacity, int Confirmed, int Attended,
    double AttendanceRate, IReadOnlyList<ParticipantDto> Participants);

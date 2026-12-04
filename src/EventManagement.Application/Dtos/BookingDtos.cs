namespace EventManagement.Application.Dtos;

public sealed record BookingDto(
    Guid Id, Guid EventId, string EventTitle, string EventLocation,
    DateTime EventStartsAtUtc, string EventStatus, string Status,
    int? WaitlistPosition, DateTime BookedAtUtc, bool Attended);

public sealed record ParticipantDto(
    Guid BookingId, Guid UserId, string FullName, string Email,
    string Status, DateTime BookedAtUtc, bool Attended);

public sealed record AttendanceRequest(bool Attended);

public sealed record NotificationDto(Guid Id, string Title, string Message, DateTime CreatedAtUtc, bool IsRead);

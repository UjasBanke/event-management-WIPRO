using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Dtos;

public sealed record EventRequest(
    [Required, StringLength(150, MinimumLength = 3)] string Title,
    [StringLength(4000)] string Description,
    EventCategory Category,
    [Required, StringLength(200)] string Location,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    [Range(1, 100000)] int Capacity);

public sealed record EventDto(
    Guid Id, string Title, string Description, string Category, string Location,
    DateTime StartsAtUtc, DateTime EndsAtUtc, int Capacity, string Status, Guid OrganiserId,
    int ConfirmedCount, int WaitlistCount, int SeatsLeft, bool IsOpenForBooking);

public sealed record EventSearchRequest(
    string? Search = null, string? Category = null, bool Upcoming = false,
    bool Manage = false, int Page = 1, int PageSize = 12);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.Dtos;

public sealed record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record ForgotPasswordRequest([Required, EmailAddress] string Email);

public sealed record ForgotPasswordResponse(string Message, string? ResetToken);

public sealed record ResetPasswordRequest(
    [Required, EmailAddress] string Email,
    [Required] string Token,
    [Required, StringLength(100, MinimumLength = 8)] string NewPassword);

public sealed record UpdateProfileRequest([Required, StringLength(100, MinimumLength = 2)] string FullName);

public sealed record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required, StringLength(100, MinimumLength = 8)] string NewPassword);

public sealed record UserDto(Guid Id, string FullName, string Email, string Role, bool IsActive, DateTime CreatedAtUtc);

public sealed record AuthResponse(string Token, DateTime ExpiresAtUtc, UserDto User);

public sealed record CreateUserRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password,
    [Required] string Role);

public sealed record ChangeRoleRequest([Required] string Role);

public sealed record SetActiveRequest(bool IsActive);

using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace EventManagement.Infrastructure.Identity;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly JwtTokenService _jwt;
    private readonly IEmailSender _email;
    private readonly AuthOptions _options;

    public AuthService(UserManager<ApplicationUser> users, JwtTokenService jwt, IEmailSender email, IOptions<AuthOptions> options)
    {
        _users = users;
        _jwt = jwt;
        _email = email;
        _options = options.Value;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        if (await _users.FindByEmailAsync(email) is not null)
            throw new ConflictException("An account with this email already exists.");

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        Ensure(await _users.CreateAsync(user, request.Password));
        // Self-registration always creates a Participant; a Super Admin promotes people to Organiser.
        Ensure(await _users.AddToRoleAsync(user, Roles.Participant));
        return BuildResponse(user, Roles.Participant);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        const string invalid = "Invalid email or password.";
        var user = await _users.FindByEmailAsync(request.Email.Trim()) ?? throw new UnauthorizedAppException(invalid);

        if (await _users.IsLockedOutAsync(user))
            throw new UnauthorizedAppException("Too many failed attempts. Please try again in a few minutes.");

        if (!await _users.CheckPasswordAsync(user, request.Password))
        {
            await _users.AccessFailedAsync(user);
            throw new UnauthorizedAppException(invalid);
        }

        if (!user.IsActive) throw new UnauthorizedAppException("This account has been disabled. Contact an administrator.");

        await _users.ResetAccessFailedCountAsync(user);
        var role = (await _users.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Participant;
        return BuildResponse(user, role);
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        // Same answer whether or not the account exists, so the endpoint can't be used to find registered e-mails.
        const string message = "If an account with that email exists, a password reset link has been sent.";
        var user = await _users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive) return new ForgotPasswordResponse(message, null);

        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var link = $"{_options.AppBaseUrl.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
        await _email.SendAsync(user.Email!, "Reset your XYZ Events password",
            $"Hi {user.FullName},\n\nUse this link to choose a new password:\n{link}\n\nIf you did not ask for this, ignore this e-mail.", ct);

        return new ForgotPasswordResponse(message, _options.ExposeResetToken ? token : null);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        const string invalid = "This reset link is invalid or has expired.";
        var user = await _users.FindByEmailAsync(request.Email.Trim()) ?? throw new DomainException(invalid);
        var result = await _users.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
            throw new DomainException(result.Errors.Any(e => e.Code == "InvalidToken")
                ? invalid
                : string.Join(" ", result.Errors.Select(e => e.Description)));
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
    }

    public async Task<UserDto> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await FindAsync(userId);
        return await ToDtoAsync(user);
    }

    public async Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await FindAsync(userId);
        user.FullName = request.FullName.Trim();
        Ensure(await _users.UpdateAsync(user));
        return await ToDtoAsync(user);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await FindAsync(userId);
        Ensure(await _users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword));
    }

    private async Task<ApplicationUser> FindAsync(Guid id) =>
        await _users.FindByIdAsync(id.ToString()) ?? throw new NotFoundException("User not found.");

    private async Task<UserDto> ToDtoAsync(ApplicationUser user)
    {
        var role = (await _users.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Participant;
        return UserMapper.ToDto(user, role);
    }

    private AuthResponse BuildResponse(ApplicationUser user, string role)
    {
        var (token, expires) = _jwt.Create(user, role);
        return new AuthResponse(token, expires, UserMapper.ToDto(user, role));
    }

    internal static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new DomainException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}

internal static class UserMapper
{
    public static UserDto ToDto(ApplicationUser u, string role) =>
        new(u.Id, u.FullName, u.Email ?? string.Empty, role, u.IsActive, u.CreatedAtUtc);
}

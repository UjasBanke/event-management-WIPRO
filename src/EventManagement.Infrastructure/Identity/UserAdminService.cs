using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using EventManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Identity;

public sealed class UserAdminService : IUserAdminService
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly AppDbContext _db;

    public UserAdminService(UserManager<ApplicationUser> users, AppDbContext db)
    {
        _users = users;
        _db = db;
    }

    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default)
    {
        var rows = await (from u in _db.Users.AsNoTracking()
                          join ur in _db.UserRoles on u.Id equals ur.UserId
                          join r in _db.Roles on ur.RoleId equals r.Id
                          orderby u.CreatedAtUtc descending
                          select new { User = u, Role = r.Name }).ToListAsync(ct);
        return rows.Select(x => UserMapper.ToDto(x.User, x.Role ?? Roles.Participant)).ToList();
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        EnsureValidRole(request.Role);
        var email = request.Email.Trim();
        if (await _users.FindByEmailAsync(email) is not null)
            throw new ConflictException("An account with this email already exists.");

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = email, Email = email,
            FullName = request.FullName.Trim(), IsActive = true, CreatedAtUtc = DateTime.UtcNow
        };
        AuthService.Ensure(await _users.CreateAsync(user, request.Password));
        AuthService.Ensure(await _users.AddToRoleAsync(user, request.Role));
        return UserMapper.ToDto(user, request.Role);
    }

    public async Task<UserDto> ChangeRoleAsync(Guid userId, string role, Guid actingUserId, CancellationToken ct = default)
    {
        EnsureValidRole(role);
        if (userId == actingUserId) throw new DomainException("You cannot change your own role.");
        var user = await _users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found.");

        var current = await _users.GetRolesAsync(user);
        if (!current.Contains(role))
        {
            if (current.Count > 0) AuthService.Ensure(await _users.RemoveFromRolesAsync(user, current));
            AuthService.Ensure(await _users.AddToRoleAsync(user, role));
        }
        return UserMapper.ToDto(user, role);
    }

    public async Task<UserDto> SetActiveAsync(Guid userId, bool isActive, Guid actingUserId, CancellationToken ct = default)
    {
        if (userId == actingUserId && !isActive) throw new DomainException("You cannot disable your own account.");
        var user = await _users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User not found.");
        user.IsActive = isActive;
        AuthService.Ensure(await _users.UpdateAsync(user));
        var role = (await _users.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Participant;
        return UserMapper.ToDto(user, role);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByRoleAsync(CancellationToken ct = default)
    {
        var counts = await (from ur in _db.UserRoles
                            join r in _db.Roles on ur.RoleId equals r.Id
                            group ur by r.Name into g
                            select new { Role = g.Key, Count = g.Count() }).ToListAsync(ct);
        return Roles.All.ToDictionary(r => r, r => counts.FirstOrDefault(c => c.Role == r)?.Count ?? 0);
    }

    private static void EnsureValidRole(string role)
    {
        if (!Roles.All.Contains(role)) throw new DomainException($"Role must be one of: {string.Join(", ", Roles.All)}.");
    }
}

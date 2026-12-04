using EventManagement.Application.Abstractions;
using EventManagement.Application.Dtos;
using EventManagement.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Api.Controllers;

/// <summary>User and role management - Super Admin only.</summary>
[ApiController]
[Authorize(Roles = Roles.SuperAdmin)]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly IUserAdminService _users;
    private readonly ICurrentUser _current;

    public UsersController(IUserAdminService users, ICurrentUser current)
    {
        _users = users;
        _current = current;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> List(CancellationToken ct) =>
        Ok(await _users.ListAsync(ct));

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _users.CreateAsync(request, ct));

    [HttpPut("{id:guid}/role")]
    public async Task<ActionResult<UserDto>> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken ct) =>
        Ok(await _users.ChangeRoleAsync(id, request.Role, _current.RequireUserId(), ct));

    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<UserDto>> SetActive(Guid id, SetActiveRequest request, CancellationToken ct) =>
        Ok(await _users.SetActiveAsync(id, request.IsActive, _current.RequireUserId(), ct));
}

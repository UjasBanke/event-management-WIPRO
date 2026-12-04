using EventManagement.Application.Abstractions;

namespace EventManagement.Api.Security;

/// <summary>Reads the signed-in user from the validated JWT (claims "sub" and "role").</summary>
public sealed class CurrentUser : ICurrentUser
{
    private readonly System.Security.Claims.ClaimsPrincipal? _principal;

    public CurrentUser(IHttpContextAccessor accessor) => _principal = accessor.HttpContext?.User;

    public bool IsAuthenticated => _principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId =>
        Guid.TryParse(_principal?.FindFirst("sub")?.Value, out var id) ? id : null;

    public bool IsInRole(string role) => _principal?.IsInRole(role) == true;
}

public static class ApiRoles
{
    public const string OrganiserOrAdmin = Domain.Common.Roles.Organiser + "," + Domain.Common.Roles.SuperAdmin;
}

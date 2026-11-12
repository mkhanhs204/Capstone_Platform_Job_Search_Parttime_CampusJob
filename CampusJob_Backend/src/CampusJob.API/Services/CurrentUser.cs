using System.Security.Claims;
using CampusJob.Application.Abstractions.Common;
using Microsoft.AspNetCore.Http;

namespace CampusJob.API.Services;

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public string? UserId =>
        User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? User?.FindFirst("sub")?.Value
        ?? User?.FindFirst("id")?.Value
        ?? User?.FindFirst("userId")?.Value;

    public string? Email =>
        User?.FindFirst(ClaimTypes.Email)?.Value
        ?? User?.FindFirst("email")?.Value;

    public string? Role =>
        User?.FindFirst(ClaimTypes.Role)?.Value
        ?? User?.FindFirst("role")?.Value;

    public string? SessionId =>
        User?.FindFirst("sid")?.Value;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
}

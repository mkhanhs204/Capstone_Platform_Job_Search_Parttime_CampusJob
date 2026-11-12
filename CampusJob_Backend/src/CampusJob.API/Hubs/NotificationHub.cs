using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CampusJob.API.Hubs;

[Authorize]
public class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(AuthenticatedUserId()));
        await base.OnConnectedAsync();
    }

    // Retain the existing client methods, but never trust the requested identity.
    public Task JoinUserGroup(string userId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, OwnGroup(userId));

    public Task LeaveUserGroup(string userId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, OwnGroup(userId));

    public static string UserGroup(string userId) => $"user-{userId}";

    private string OwnGroup(string requestedUserId)
    {
        var userId = AuthenticatedUserId();
        if (!string.Equals(requestedUserId, userId, StringComparison.Ordinal))
            throw new HubException($"{ErrorCode.NotificationGroupForbidden.Code}: {ErrorCode.NotificationGroupForbidden.Message}");
        return UserGroup(userId);
    }

    private string AuthenticatedUserId()
    {
        var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? Context.User?.FindFirst("sub")?.Value;
        if (Context.User?.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(userId))
            throw new HubException($"{ErrorCode.AuthenticationRequired.Code}: {ErrorCode.AuthenticationRequired.Message}");
        return userId;
    }
}

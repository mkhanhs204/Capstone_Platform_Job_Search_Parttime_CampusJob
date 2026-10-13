using CampusJob.API.Authorization.Policies;
using Microsoft.AspNetCore.Authorization;

namespace CampusJob.API.Authorization.Handlers;

public class ResourceOwnerHandler : AuthorizationHandler<ResourceOwnerRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ResourceOwnerRequirement requirement)
    {
        // Sample handler verifying resource ownership
        if (context.User.Identity?.IsAuthenticated == true)
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}

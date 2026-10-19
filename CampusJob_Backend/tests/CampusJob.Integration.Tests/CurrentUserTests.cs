using System.Security.Claims;
using CampusJob.API.Services;
using Microsoft.AspNetCore.Http;

namespace CampusJob.Integration.Tests;

public class CurrentUserTests
{
    [Fact]
    public void CurrentUser_ShouldReadClaimsProducedByAuthenticationBranch()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim(ClaimTypes.Email, "student@example.com"),
            new Claim(ClaimTypes.Role, "JOBSEEKER")
        ], "Test"));
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        var currentUser = new CurrentUser(accessor);

        Assert.True(currentUser.IsAuthenticated);
        Assert.Equal("user-123", currentUser.UserId);
        Assert.Equal("student@example.com", currentUser.Email);
        Assert.Equal("JOBSEEKER", currentUser.Role);
    }

    [Fact]
    public void CurrentUser_ShouldFallBackToJwtClaimNames()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "user-456"),
            new Claim("email", "fallback@example.com"),
            new Claim("role", "JOBSEEKER")
        ], "Test"));
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        var currentUser = new CurrentUser(accessor);

        Assert.Equal("user-456", currentUser.UserId);
        Assert.Equal("fallback@example.com", currentUser.Email);
        Assert.Equal("JOBSEEKER", currentUser.Role);
    }
}

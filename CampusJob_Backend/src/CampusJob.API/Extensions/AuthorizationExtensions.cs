using CampusJob.Domain.Enums;

namespace CampusJob.API.Extensions;

public static class AuthorizationExtensions
{
    public static IServiceCollection AddCustomAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy("AdminOnly", policy => policy.RequireRole(UserRole.Admin.ToString()));
            options.AddPolicy("RecruiterOnly", policy => policy.RequireRole(UserRole.Recruiter.ToString()));
            options.AddPolicy("JobSeekerOnly", policy => policy.RequireRole(UserRole.JobSeeker.ToString()));
            options.AddPolicy("ModeratorOrAdmin", policy => policy.RequireRole(UserRole.Moderator.ToString(), UserRole.Admin.ToString()));
        });

        return services;
    }
}

using CampusJob.Domain.Enums;

namespace CampusJob.API.Extensions;

public static class AuthorizationExtensions
{
    public static IServiceCollection AddCustomAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy("AdminOnly", policy => policy.RequireRole(UserRole.Admin.ToString().ToUpperInvariant()));
            options.AddPolicy("RecruiterOnly", policy => policy.RequireRole(UserRole.Recruiter.ToString().ToUpperInvariant()));
            options.AddPolicy("JobSeekerOnly", policy => policy.RequireRole(UserRole.JobSeeker.ToString().ToUpperInvariant()));
            options.AddPolicy("ManagerOrAdmin", policy => policy.RequireRole(UserRole.Manager.ToString().ToUpperInvariant(), UserRole.Admin.ToString().ToUpperInvariant()));
        });

        return services;
    }
}

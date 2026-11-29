using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Authentication.Services;

internal static class RegistrationProfile
{
    public static Task AddAsync(IUserRepository users, string userId, string accountType, string? companyName,
        CancellationToken cancellationToken)
    {
        // MySQL requires a location even before the account owner sets an address.
        var defaultLocation = new Point(105.8342, 21.0278) { SRID = 4326 };
        if (accountType == "JOBSEEKER")
        {
            return users.AddJobSeekerProfileAsync(new JobSeeker
            {
                Id = userId,
                Location = defaultLocation,
                ProfileVisibility = ProfileVisibility.Hidden
            }, cancellationToken);
        }

        return users.AddRecruiterProfileAsync(new Recruiter
        {
            Id = userId,
            CompanyName = companyName!.Trim(),
            Location = defaultLocation,
            IsVerified = false
        }, new RecruiterQuota
        {
            RecruiterId = userId,
            NormalPostsRemaining = 5,
            UrgentPostsRemaining = 3
        }, cancellationToken);
    }
}

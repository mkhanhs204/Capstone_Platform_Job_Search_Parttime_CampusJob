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
        // MySQL requires a non-null SRID 4326 POINT even before the account owner sets an address.
        // JobSeeker defaults to (0, 0) so MatchingCoordinator detects unconfigured location accurately.
        if (accountType == "JOBSEEKER")
        {
            return users.AddJobSeekerProfileAsync(new JobSeeker
            {
                Id = userId,
                Location = new Point(0, 0) { SRID = 4326 },
                ProfileVisibility = ProfileVisibility.Hidden
            }, cancellationToken);
        }

        var defaultRecruiterLocation = new Point(105.8342, 21.0278) { SRID = 4326 };
        return users.AddRecruiterProfileAsync(new Recruiter
        {
            Id = userId,
            CompanyName = companyName!.Trim(),
            Location = defaultRecruiterLocation,
            IsVerified = false
        }, new RecruiterQuota
        {
            RecruiterId = userId,
            NormalPostsRemaining = 5,
            UrgentPostsRemaining = 3
        }, cancellationToken);
    }
}

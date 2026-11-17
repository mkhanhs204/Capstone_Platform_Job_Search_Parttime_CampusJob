using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs;

public static class CandidateContactPolicy
{
    // The caller must first authorize the recruiter against the job/application.
    public static bool CanView(ApplicationStatus status) =>
        status is ApplicationStatus.Confirmed or ApplicationStatus.Completed or ApplicationStatus.NoShow;
}

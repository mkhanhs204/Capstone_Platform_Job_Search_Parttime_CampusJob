using CampusJob.Application.Features.Applications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications;

public static class ApplicationContactPolicy
{
    // The caller must authorize the current party against the application first.
    public static bool CanView(ApplicationStatus status) =>
        status is ApplicationStatus.Confirmed or ApplicationStatus.Completed or ApplicationStatus.NoShow;

    public static RecruiterContactDto? GetRecruiterContact(ApplicationStatus status, Recruiter? recruiter) =>
        CanView(status) && recruiter?.HasContactMethod() == true
            ? new RecruiterContactDto(recruiter.ContactPhone, recruiter.ContactEmail)
            : null;
}

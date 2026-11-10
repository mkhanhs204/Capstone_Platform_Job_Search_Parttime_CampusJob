using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences;

public sealed class WorkExperienceValidator
{
    public void Validate(string? role, string? organization, EmploymentType? employmentType, DateOnly? startDate,
        DateOnly? endDate, bool isCurrent, string? recurringShift, string? description)
    {
        if (string.IsNullOrWhiteSpace(role) || role.Trim().Length > JobSeekerWorkExperience.RoleMaxLength)
            throw new AppException(ErrorCode.WorkExperienceRoleInvalid);
        if (string.IsNullOrWhiteSpace(organization) || organization.Trim().Length > JobSeekerWorkExperience.OrganizationMaxLength)
            throw new AppException(ErrorCode.WorkExperienceOrganizationInvalid);
        if (!employmentType.HasValue || !Enum.IsDefined(employmentType.Value))
            throw new AppException(ErrorCode.WorkExperienceEmploymentTypeInvalid);
        if (!startDate.HasValue || startDate.Value == default || (isCurrent && endDate.HasValue) ||
            (!isCurrent && (!endDate.HasValue || endDate.Value < startDate.Value)))
            throw new AppException(ErrorCode.WorkExperiencePeriodInvalid);
        if (recurringShift?.Trim().Length > JobSeekerWorkExperience.RecurringShiftMaxLength ||
            description?.Trim().Length > JobSeekerWorkExperience.DescriptionMaxLength)
            throw new AppException(ErrorCode.WorkExperienceTextTooLong);
    }

    public void ValidateId(long id)
    {
        if (id <= 0) throw new AppException(ErrorCode.WorkExperienceIdInvalid);
    }

    public void ValidateVersion(Guid version)
    {
        if (version == Guid.Empty) throw new AppException(ErrorCode.WorkExperienceVersionRequired);
    }
}

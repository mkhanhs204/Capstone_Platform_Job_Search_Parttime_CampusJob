using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.UpdateWorkExperience;

public sealed class UpdateWorkExperienceHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    IUnitOfWork unitOfWork, IClock clock, WorkExperienceValidator validator)
{
    public async Task<Result<WorkExperienceDto>> HandleAsync(long workExperienceId, UpdateWorkExperienceCommand command,
        CancellationToken cancellationToken = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.AuthenticationRequired);
        validator.ValidateId(workExperienceId);
        validator.ValidateVersion(command.Version);
        validator.Validate(command.Role, command.Organization, command.EmploymentType, command.StartDate,
            command.EndDate, command.IsCurrent, command.RecurringShift, command.Description);
        var experience = await experiences.GetOwnedAsync(owner, workExperienceId, true, cancellationToken)
            ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
        if (experience.Version != command.Version) throw new AppException(ErrorCode.ConcurrencyConflict);

        experience.Update(command.Role!, command.Organization!, command.EmploymentType!.Value, command.StartDate!.Value,
            command.EndDate, command.IsCurrent, command.RecurringShift, command.Description, clock.UtcNow);
        // EF also checks the original version in SQL, covering a second writer after the read above.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<WorkExperienceDto>.Success(WorkExperienceDto.From(experience));
    }
}

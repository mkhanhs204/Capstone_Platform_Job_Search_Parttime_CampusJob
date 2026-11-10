using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.CreateWorkExperience;

public sealed class CreateWorkExperienceHandler(ICurrentUser currentUser, IJobSeekerRepository profiles,
    IJobSeekerWorkExperienceRepository experiences, IUnitOfWork unitOfWork, IClock clock, WorkExperienceValidator validator)
{
    public async Task<Result<WorkExperienceDto>> HandleAsync(CreateWorkExperienceCommand command, CancellationToken cancellationToken = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.AuthenticationRequired);
        validator.Validate(command.Role, command.Organization, command.EmploymentType, command.StartDate,
            command.EndDate, command.IsCurrent, command.RecurringShift, command.Description);
        if (!await profiles.ExistsAsync(owner, cancellationToken)) throw new AppException(ErrorCode.JobSeekerNotFound);

        var experience = JobSeekerWorkExperience.Create(owner, command.Role!, command.Organization!, command.EmploymentType!.Value,
            command.StartDate!.Value, command.EndDate, command.IsCurrent, command.RecurringShift, command.Description, clock.UtcNow);
        experiences.Add(experience);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<WorkExperienceDto>.Success(WorkExperienceDto.From(experience));
    }
}

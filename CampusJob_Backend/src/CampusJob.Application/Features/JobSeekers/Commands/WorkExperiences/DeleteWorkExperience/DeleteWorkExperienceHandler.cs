using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.DeleteWorkExperience;

public sealed class DeleteWorkExperienceHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    IUnitOfWork unitOfWork, WorkExperienceValidator validator)
{
    public async Task<Result> HandleAsync(DeleteWorkExperienceCommand command, CancellationToken cancellationToken = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.AuthenticationRequired);
        validator.ValidateId(command.WorkExperienceId);
        validator.ValidateVersion(command.Version);
        var experience = await experiences.GetOwnedAsync(owner, command.WorkExperienceId, true, cancellationToken)
            ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
        if (experience.Version != command.Version) throw new AppException(ErrorCode.ConcurrencyConflict);
        experiences.Remove(experience);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.DeleteWorkExperience;

public sealed class DeleteWorkExperienceHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    IUnitOfWork unitOfWork, WorkExperienceValidator validator, IWorkExperienceEvidenceRepository evidence, IClock clock)
{
    public async Task<Result> HandleAsync(DeleteWorkExperienceCommand command, CancellationToken cancellationToken = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.AuthenticationRequired);
        validator.ValidateId(command.WorkExperienceId);
        validator.ValidateVersion(command.Version);
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var experience = await experiences.GetOwnedForUpdateAsync(owner, command.WorkExperienceId, cancellationToken)
                ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
            if (experience.Version != command.Version) throw new AppException(ErrorCode.ConcurrencyConflict);
            foreach (var item in experience.Evidence)
                evidence.EnqueueCleanup(new WorkExperienceEvidenceCleanup { OwnerId = owner, WorkExperienceId = experience.Id,
                    StorageReference = item.StorageReference, NextAttemptAtUtc = clock.UtcNow });
            experiences.Remove(experience);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result.Success();
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await unitOfWork.RollbackTransactionAsync(recovery.Token); throw;
        }
    }
}

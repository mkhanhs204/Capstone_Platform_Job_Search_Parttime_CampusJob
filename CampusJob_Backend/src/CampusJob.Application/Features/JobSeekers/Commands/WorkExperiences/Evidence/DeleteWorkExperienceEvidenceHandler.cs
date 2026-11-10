using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;

public sealed class DeleteWorkExperienceEvidenceHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    IWorkExperienceEvidenceRepository evidence, IUnitOfWork unit, IClock clock, WorkExperienceValidator validator)
{
    public async Task<Result<WorkExperienceDto>> HandleAsync(DeleteWorkExperienceEvidenceCommand command, CancellationToken token = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner)) throw new AppException(ErrorCode.AuthenticationRequired);
        validator.ValidateId(command.WorkExperienceId); validator.ValidateVersion(command.Version);
        await unit.BeginReadCommittedTransactionAsync(token);
        try
        {
            var experience = await experiences.GetOwnedForUpdateAsync(owner, command.WorkExperienceId, token)
                ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
            if (experience.Version != command.Version) throw new AppException(ErrorCode.ConcurrencyConflict);
            var item = experience.Evidence.SingleOrDefault(e => e.Id == command.EvidenceId)
                ?? throw new AppException(ErrorCode.WorkExperienceEvidenceNotFound);
            evidence.EnqueueCleanup(new WorkExperienceEvidenceCleanup { OwnerId = owner, WorkExperienceId = experience.Id,
                StorageReference = item.StorageReference, NextAttemptAtUtc = clock.UtcNow });
            experience.Evidence.Remove(item); evidence.Remove(item); experience.TouchEvidence(clock.UtcNow);
            await unit.SaveChangesAsync(token); await unit.CommitTransactionAsync(token);
            return Result<WorkExperienceDto>.Success(WorkExperienceDto.From(experience));
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await unit.RollbackTransactionAsync(recovery.Token); throw;
        }
    }
}

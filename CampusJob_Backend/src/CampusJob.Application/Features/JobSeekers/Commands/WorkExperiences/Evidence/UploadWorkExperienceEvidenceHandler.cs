using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;

public sealed class UploadWorkExperienceEvidenceHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    IWorkExperienceEvidenceRepository evidence, IWorkExperienceEvidenceStorage storage, IUnitOfWork unit,
    IClock clock, WorkExperienceValidator validator, WorkExperienceEvidenceValidator fileValidator,
    ILogger<UploadWorkExperienceEvidenceHandler> logger)
{
    public async Task<Result<WorkExperienceDto>> HandleAsync(UploadWorkExperienceEvidenceCommand command, CancellationToken token = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner)) throw new AppException(ErrorCode.AuthenticationRequired);
        validator.ValidateId(command.WorkExperienceId); validator.ValidateVersion(command.Version);
        var (name, format, contentType) = fileValidator.Validate(command);
        var preflight = await experiences.GetOwnedAsync(owner, command.WorkExperienceId, false, token)
            ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
        Check(preflight, command.Version);
        await using var content = await fileValidator.ReadAsync(command, format, token);
        // Do not hold a DB lock during a network upload.
        var reference = await storage.UploadAsync(content, format, owner, command.WorkExperienceId, token);
        var commitAttempted = false;
        try
        {
            await unit.BeginReadCommittedTransactionAsync(token);
            var experience = await experiences.GetOwnedForUpdateAsync(owner, command.WorkExperienceId, token)
                ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
            Check(experience, command.Version);
            var now = clock.UtcNow;
            var item = new JobSeekerWorkExperienceEvidence { WorkExperienceId = experience.Id, WorkExperience = experience,
                StorageReference = reference, OriginalFileName = name, ContentType = contentType,
                UploadedAtUtc = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc) };
            experience.Evidence.Add(item); evidence.Add(item); experience.TouchEvidence(now);
            await unit.SaveChangesAsync(token);
            commitAttempted = true;
            await unit.CommitTransactionAsync(token);
            return Result<WorkExperienceDto>.Success(WorkExperienceDto.From(experience));
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var rolledBack = false;
            try { await unit.RollbackTransactionAsync(recovery.Token); rolledBack = true; }
            catch { logger.LogWarning("Evidence transaction rollback could not be confirmed."); }
            if (!commitAttempted && rolledBack)
            {
                try { await storage.DeleteAsync(reference, owner, command.WorkExperienceId, recovery.Token); }
                catch { logger.LogWarning("Uncommitted evidence requires storage reconciliation."); }
            }
            else logger.LogWarning("Evidence persistence outcome is uncertain; retaining the stored image.");
            throw;
        }
    }
    private static void Check(JobSeekerWorkExperience experience, Guid version)
    {
        if (experience.Version != version) throw new AppException(ErrorCode.ConcurrencyConflict);
        if (experience.Evidence.Count >= JobSeekerWorkExperience.MaxEvidenceCount) throw new AppException(ErrorCode.WorkExperienceEvidenceLimit);
    }
}

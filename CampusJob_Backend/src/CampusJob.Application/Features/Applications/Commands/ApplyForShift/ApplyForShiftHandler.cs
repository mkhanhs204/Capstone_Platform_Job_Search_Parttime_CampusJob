using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public class ApplyForShiftHandler(
    IApplicationRepository applicationRepository,
    IShiftRepository shiftRepository,
    IUnitOfWork unitOfWork,
    ApplyForShiftValidator validator,
    ICurrentUser currentUser,
    IUserRepository userRepository,
    IJobSeekerCvRepository cvRepository,
    IProtectedDocumentStorage storage,
    IClock clock,
    IAnomalySpamTracker? spamTracker = null,
    ILogger<ApplyForShiftHandler>? logger = null)
{
    public async Task<Result<long>> HandleAsync(ApplyForShiftCommand command, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        validator.Validate(command);
        // Phase 1 publishes the target contract; the multi-type submission flow is enabled in phase 2.
        if (!command.JobTimeSlotId.HasValue || command.JobRecurringShiftId.HasValue)
            throw new AppException(ErrorCode.ApplicationTargetNotSupported);
        var user = await userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null || user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            // Same owner lock as CV mutations; confirmation writers must share this lock order.
            var profile = await cvRepository.GetForUpdateAsync(userId, cancellationToken);
            if (profile is null) throw new AppException(ErrorCode.JobSeekerNotFound);
            var shift = await shiftRepository.GetByIdAsync(command.JobTimeSlotId.Value, cancellationToken);
            if (shift is null) throw new AppException(ErrorCode.JobShiftNotFound);
            if (command.JobId.HasValue && command.JobId.Value != shift.JobId)
                throw new AppException(ErrorCode.ApplicationTargetInvalid);
            var now = clock.UtcNow;
            if (shift.Job is null || !JobPublicationRules.IsPublic(shift.Job, now))
                throw new AppException(ErrorCode.JobNotFound);
            if (!CampusJob.Domain.Rules.ShiftTimeRules.IsValidShift(shift.WorkDate, shift.StartTime, shift.EndTime) ||
                now >= VietnamTimeHelper.GetShiftStartUtc(shift))
                throw new AppException(ErrorCode.ApplicationShiftUnavailable);
            if (await applicationRepository.HasAlreadyAppliedAsync(userId, shift.Id, cancellationToken))
                throw new AppException(ErrorCode.ApplicationAlreadyExists);
            if (await applicationRepository.HasConfirmedShiftConflictAsync(
                userId, shift.WorkDate, shift.StartTime, shift.EndTime, cancellationToken))
                throw new AppException(ErrorCode.ApplicationConfirmedShiftConflict);

            var occupied = shift.Applications?.Count(a => a.Status == ApplicationStatus.Confirmed 
                || (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now)) ?? 0;
            if (shift.Vacancies > 0 && occupied >= shift.Vacancies)
                throw new AppException(ErrorCode.ShiftVacanciesFull);


            string? snapshot = null;
            if (command.AttachCurrentCv)
            {
                snapshot = profile.JobSeekerCv?.FileUrl;
                if (string.IsNullOrWhiteSpace(snapshot)) throw new AppException(ErrorCode.CvNotFound);
                // Cloudinary validates/signs locally, without network I/O. Never persist the signed URL.
                await storage.CreateReadAccessAsync(snapshot, userId, false, cancellationToken);
            }
            var application = new Domain.Entities.Application
            {
                JobSeekerId = userId, JobTimeSlotId = shift.Id, JobId = shift.JobId,
                CoverLetter = string.IsNullOrWhiteSpace(command.CoverNote) ? null : command.CoverNote.Trim(),
                CvSnapshotUrl = snapshot, AppliedAtUtc = now, UpdatedAtUtc = now, StatusReason = "JOBSEEKER_APPLIED"
            };
            application.ApplicationStatusHistories.Add(new ApplicationStatusHistory
            {
                ActorUserId = userId, NewStatus = "PENDING", ReasonCode = "JOBSEEKER_APPLIED", CreatedAtUtc = now
            });
            // Queue screening in the same transaction; processing is asynchronous.
            if (shift.Job.JobCandidateCriteria.Count > 0)
                application.AiScreeningTask = new AiScreeningTask
                {
                    Status = AiScreeningTaskStatus.Pending, CreatedAtUtc = now, UpdatedAtUtc = now
                };
            await applicationRepository.AddAsync(application, cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);

            // Ghi nhận telemetry hành động để phát hiện spam ngầm (NS-17)
            if (spamTracker != null)
            {
                await spamTracker.RecordActivityAsync(userId, "APPLICATION_SUBMIT", cancellationToken: cancellationToken);
            }

            return Result<long>.Success(application.Id);
        }
        catch
        {
            // Request cancellation must not prevent rollback; preserve the original exception.
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception rollbackError) { logger?.LogError(rollbackError, "Application transaction rollback failed."); }
            throw;
        }
    }
}

using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.CandidateEvaluations;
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
    ILogger<ApplyForShiftHandler>? logger = null, IApplicationRepository? jobs = null)
{
    public async Task<Result<long>> HandleAsync(ApplyForShiftCommand command, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        validator.Validate(command);
        var user = await userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null || user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        if (jobs is null) await unitOfWork.BeginTransactionAsync(cancellationToken);
        else await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            // Same owner lock as CV mutations; confirmation writers must share this lock order.
            var profile = await cvRepository.GetForUpdateAsync(userId, cancellationToken);
            if (profile is null) throw new AppException(ErrorCode.JobSeekerNotFound);
            var shift = command.JobTimeSlotId.HasValue ? await shiftRepository.GetByIdAsync(command.JobTimeSlotId.Value, cancellationToken) : null;
            var job = jobs is null ? shift?.Job : await jobs.GetForApplicationUpdateAsync(command.JobId ?? shift?.JobId ?? 0, cancellationToken);
            if (job is null) throw new AppException(command.JobTimeSlotId.HasValue ? ErrorCode.JobShiftNotFound : ErrorCode.JobNotFound);
            if (jobs is not null && !ApplicationTargetRules.IsValid(job.JobType, job.Id, command.JobTimeSlotId, command.JobRecurringShiftId)) throw new AppException(ErrorCode.ApplicationTargetInvalid);
            if (shift is not null && shift.JobId != job.Id)
                throw new AppException(ErrorCode.ApplicationTargetInvalid);
            if (jobs is not null && command.JobTimeSlotId.HasValue)
                shift = job.JobTimeSlots.SingleOrDefault(item => item.Id == command.JobTimeSlotId.Value);
            var recurring = command.JobRecurringShiftId.HasValue ? job.RecurringShifts.SingleOrDefault(r => r.Id == command.JobRecurringShiftId) : null;
            if (command.JobRecurringShiftId.HasValue && recurring is null) throw new AppException(ErrorCode.ApplicationTargetInvalid);
            if (command.JobTimeSlotId.HasValue && shift is null) throw new AppException(ErrorCode.JobShiftNotFound);
            if (command.JobId.HasValue && command.JobId.Value != job.Id)
                throw new AppException(ErrorCode.ApplicationTargetInvalid);
            var now = clock.UtcNow;
            if (!JobPublicationRules.IsPublic(job, now))
                throw new AppException(ErrorCode.JobNotFound);
            var target = new Domain.Entities.Application { JobSeekerId = userId, JobId = job.Id, Job = job,
                JobTimeSlotId = command.JobTimeSlotId, JobTimeSlot = shift, JobRecurringShiftId = command.JobRecurringShiftId, JobRecurringShift = recurring };
            if (CampusJob.Application.Features.Offers.OfferDeadlinePolicy.GetMaximumDeadlineUtc(target, now) is null)
                throw new AppException(ErrorCode.ApplicationShiftUnavailable);
            if (jobs is null)
            {
                if (await applicationRepository.HasAlreadyAppliedAsync(userId, shift!.Id, cancellationToken)) throw new AppException(ErrorCode.ApplicationAlreadyExists);
                if (await applicationRepository.HasConfirmedShiftConflictAsync(userId, shift.WorkDate, shift.StartTime, shift.EndTime, cancellationToken)) throw new AppException(ErrorCode.ApplicationConfirmedShiftConflict);
            }
            else
            {
                var own = await applicationRepository.GetSeekerApplicationsAsync(userId, cancellationToken);
                if (own.Any(a => a.JobId == job.Id && a.JobTimeSlotId == target.JobTimeSlotId && a.JobRecurringShiftId == target.JobRecurringShiftId)) throw new AppException(ErrorCode.ApplicationAlreadyExists);
                if (own.Any(a => a.Status == ApplicationStatus.Confirmed && CampusJob.Application.Features.Applications.ApplicationWorkSchedule.Overlaps(target, a))) throw new AppException(ErrorCode.ApplicationConfirmedShiftConflict);
            }
            var reservations = job.Applications.Concat(shift?.Applications ?? []).ToArray();
            var capacity = new CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot([], [], reservations).Capacity(target, now, false);
            if (capacity.Available <= 0 && (jobs is not null || shift?.Vacancies > 0)) throw new AppException(ErrorCode.ShiftVacanciesFull);

            string? snapshot = null;
            if (command.AttachCurrentCv)
            {
                snapshot = profile.JobSeekerCv?.FileUrl;
                if (string.IsNullOrWhiteSpace(snapshot)) throw new AppException(ErrorCode.CvNotFound);
                // Cloudinary validates/signs locally, without network I/O. Never persist the signed URL.
                await storage.CreateReadAccessAsync(snapshot, userId, false, cancellationToken);
            }
            // Without the seeker's consent the profile never reaches the AI, so no task is queued.
            var allowsAi = command.AiScreeningConsent && job.JobCandidateCriteria.Count > 0;
            var application = new Domain.Entities.Application
            {
                AiConsentAtUtc = allowsAi ? now : null,
                AiConsentVersion = allowsAi ? AiScreeningConsent.CurrentVersion : null,
                JobSeekerId = userId, JobTimeSlotId = command.JobTimeSlotId, JobRecurringShiftId = command.JobRecurringShiftId, JobId = job.Id,
                CoverLetter = string.IsNullOrWhiteSpace(command.CoverNote) ? null : command.CoverNote.Trim(),
                CvSnapshotUrl = snapshot, AppliedAtUtc = now, UpdatedAtUtc = now, StatusReason = "JOBSEEKER_APPLIED"
            };
            application.ApplicationStatusHistories.Add(new ApplicationStatusHistory
            {
                ActorUserId = userId, NewStatus = "PENDING", ReasonCode = "JOBSEEKER_APPLIED", CreatedAtUtc = now
            });
            // Queue screening in the same transaction; processing is asynchronous.
            if (allowsAi)
                application.AiScreeningTask = new AiScreeningTask
                {
                    Status = AiScreeningTaskStatus.Pending, CreatedAtUtc = now, UpdatedAtUtc = now
                };
            await applicationRepository.AddAsync(application, cancellationToken);
            if (application.Id <= 0)
                await unitOfWork.SaveChangesAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(job.RecruiterId) && application.Id > 0)
            {
                var applicantName = !string.IsNullOrWhiteSpace(user.FullName) ? user.FullName.Trim() : user.Username;
                var targetUrl = $"/r/job/{job.Id}";
                await applicationRepository.AddNotificationWithOutboxAsync(new Notification
                {
                    UserId = job.RecruiterId,
                    NotificationType = "NEW_APPLICATION",
                    Title = "Có ứng viên mới nộp hồ sơ",
                    Content = $"{applicantName} vừa nộp hồ sơ ứng tuyển công việc '{job.Title}'.",
                    CreatedAtUtc = now
                }, new NotificationOutbox
                {
                    EventKey = $"APP_STATUS:{application.Id}:SUBMITTED:{job.RecruiterId}",
                    EventType = "NEW_APPLICATION",
                    RecipientUserId = job.RecruiterId,
                    ApplicationId = application.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        applicationId = application.Id,
                        jobId = job.Id,
                        jobTimeSlotId = application.JobTimeSlotId,
                        jobRecurringShiftId = application.JobRecurringShiftId,
                        applicantName,
                        targetUrl,
                        newStatus = "PENDING",
                        reasonCode = "JOBSEEKER_APPLIED",
                        occurredAtUtc = now
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = now
                }, cancellationToken);
            }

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

using System.Globalization;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Features.Jobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Moderation.Commands.DecideJobModeration;

public sealed class DecideJobModerationHandler
{
    public const int MaxJobRejectionWarnings = 5;

    private readonly IJobModerationDecisionRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuthSessionService? _authSessionService;
    private readonly IModerationNotificationService? _moderationNotificationService;
    private readonly IClock? _clock;

    public DecideJobModerationHandler(
        IJobModerationDecisionRepository repository,
        IUnitOfWork unitOfWork,
        IAuthSessionService? authSessionService = null,
        IModerationNotificationService? moderationNotificationService = null,
        IClock? clock = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _authSessionService = authSessionService;
        _moderationNotificationService = moderationNotificationService;
        _clock = clock;
    }

    public async Task<DecideJobModerationOutcome> HandleAsync(
        DecideJobModerationCommand command,
        CancellationToken cancellationToken = default)
    {
        var job = await _repository.GetJobWithRecruiterAndUserAsync(command.JobId, cancellationToken);
        if (job is null)
        {
            return DecideJobModerationOutcome.NotFound($"Không tìm thấy tin tuyển dụng #{command.JobId}.");
        }

        var dec = (command.Decision ?? string.Empty).Trim().ToUpperInvariant();
        var trimmedNote = string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim();
        var prevStatus = job.ManagerModerationStatus;
        var nowUtc = _clock?.UtcNow ?? DateTime.UtcNow;
        var isExpired = job.Status == JobStatus.Expired
            || (job.ExpiredAtUtc.HasValue && job.ExpiredAtUtc.Value <= nowUtc);

        if (job.Status == JobStatus.Draft)
        {
            return DecideJobModerationOutcome.BadRequest("Không thể kiểm duyệt tin đang ở trạng thái Bản nháp (DRAFT).");
        }

        ModerationActionAction actionEnum;
        JobManagerModerationStatus newStatus;
        string normalizedDecision;

        bool quotaRefunded = false;
        string? refundedQuotaType = null;
        bool warningIssued = false;
        int warningCount = job.Recruiter?.JobRejectionWarningCount ?? 0;
        bool accountLocked = false;
        string? accountLockReason = null;
        User? lockedUser = null;

        if (dec is "APPROVED" or "APPROVE")
        {
            if (job.Status == JobStatus.Closed)
            {
                return DecideJobModerationOutcome.BadRequest("Không thể duyệt lại tin tuyển dụng đã đóng (CLOSED).");
            }

            if (isExpired)
            {
                return DecideJobModerationOutcome.BadRequest("Không thể duyệt lại tin tuyển dụng đã hết hạn (EXPIRED).");
            }

            if (prevStatus == JobManagerModerationStatus.Rejected
                && await _repository.HasQuotaRefundForJobAsync(job.Id, cancellationToken))
            {
                return DecideJobModerationOutcome.BadRequest(
                    "Tin tuyển dụng này đã bị từ chối thẳng và đã hoàn lượt đăng tin, không thể phê duyệt lại. Nhà tuyển dụng vui lòng tạo tin mới.");
            }

            normalizedDecision = "APPROVED";
            actionEnum = ModerationActionAction.Approve;
            newStatus = JobManagerModerationStatus.Approved;
        }
        else if (dec is "CHANGES_REQUESTED" or "CHANGES")
        {
            if (job.Status == JobStatus.Closed || isExpired)
            {
                return DecideJobModerationOutcome.BadRequest("Không thể yêu cầu chỉnh sửa đối với tin đã đóng hoặc đã hết hạn.");
            }

            if (prevStatus == JobManagerModerationStatus.Rejected)
            {
                return DecideJobModerationOutcome.BadRequest("Tin tuyển dụng đã bị từ chối thẳng, không thể chuyển sang trạng thái yêu cầu chỉnh sửa.");
            }

            if (string.IsNullOrWhiteSpace(trimmedNote))
            {
                return DecideJobModerationOutcome.BadRequest("Vui lòng nhập nội dung yêu cầu chỉnh sửa để nhà tuyển dụng biết cần cập nhật gì.");
            }

            normalizedDecision = "CHANGES_REQUESTED";
            actionEnum = ModerationActionAction.Reject; // ghi vết phản hồi yêu cầu sửa (NewStatus = ChangesRequested)
            newStatus = JobManagerModerationStatus.ChangesRequested;
        }
        else if (dec is "REJECTED" or "REJECT")
        {
            if (prevStatus == JobManagerModerationStatus.Rejected)
            {
                return DecideJobModerationOutcome.BadRequest("Tin tuyển dụng này đã bị từ chối trước đó.");
            }

            if (string.IsNullOrWhiteSpace(trimmedNote))
            {
                return DecideJobModerationOutcome.BadRequest("Vui lòng nhập lý do từ chối tin tuyển dụng.");
            }

            normalizedDecision = "REJECTED";
            actionEnum = ModerationActionAction.Reject;
            newStatus = JobManagerModerationStatus.Rejected;
        }
        else
        {
            return DecideJobModerationOutcome.BadRequest(
                $"Quyết định '{command.Decision}' không hợp lệ. Hỗ trợ: APPROVED, REJECTED, CHANGES_REQUESTED.");
        }

        await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            if (newStatus == JobManagerModerationStatus.Approved)
            {
                job.ManagerModerationStatus = newStatus;

                // Mở hiển thị lại nếu tin bị ẩn do AI rule (Pending) / ChangesRequested / Rejected;
                // giữ nguyên trạng thái ẩn nếu NTD tự tạm ẩn sau khi đã được duyệt.
                if (prevStatus is JobManagerModerationStatus.Rejected
                    or JobManagerModerationStatus.Pending
                    or JobManagerModerationStatus.ChangesRequested)
                {
                    job.IsHidden = false;
                }

                if (job.FeaturedScore <= 0 && JobPublicationRules.IsPublic(job, nowUtc))
                {
                    job.FeaturedScore = FeaturedJobScoring.Compute(
                        new FeaturedJobScoringInput(
                            job.Urgent,
                            job.CreatedAtUtc,
                            ValidApplicationCount: 0,
                            SaveCount: 0,
                            ViewCount: job.ViewCount,
                            HasAvailableShift: JobAvailability.Count(job, nowUtc) > 0,
                            RecruiterIsVerified: job.Recruiter?.IsVerified ?? true,
                            ConfirmedReportCount: 0,
                            PendingReportCount: 0),
                        nowUtc,
                        new FeaturedJobScoringWeights());
                    job.FeaturedScoreUpdatedAtUtc = nowUtc;
                }
            }
            else if (newStatus == JobManagerModerationStatus.ChangesRequested)
            {
                // Change Request: KHÔNG hoàn quota và KHÔNG tăng cảnh cáo để nhà tuyển dụng chỉnh sửa & gửi duyệt lại.
                job.ManagerModerationStatus = newStatus;
            }
            else
            {
                job.ManagerModerationStatus = newStatus;
                job.IsHidden = true;

                var isDirectRejectionFromReview = prevStatus is JobManagerModerationStatus.Pending
                    or JobManagerModerationStatus.ChangesRequested;

                if (isDirectRejectionFromReview)
                {
                    // 1. Hoàn lại quota đăng tin (chống hoàn trùng theo JobId)
                    var alreadyRefunded = await _repository.HasQuotaRefundForJobAsync(job.Id, cancellationToken);
                    if (!alreadyRefunded)
                    {
                        var deduction = await _repository.GetLatestJobPostingDeductionAsync(
                            job.Id, job.RecruiterId, cancellationToken);

                        var refundType = deduction?.QuotaType
                            ?? (job.Urgent ? RecruiterQuotaLedgerQuotaType.Urgent : RecruiterQuotaLedgerQuotaType.Normal);

                        var quota = await _repository.GetQuotaForUpdateAsync(job.RecruiterId, cancellationToken);
                        if (quota is null)
                        {
                            quota = new RecruiterQuota
                            {
                                RecruiterId = job.RecruiterId,
                                NormalPostsRemaining = 0,
                                UrgentPostsRemaining = 0
                            };
                            await _repository.AddQuotaAsync(quota, cancellationToken);
                        }

                        if (refundType == RecruiterQuotaLedgerQuotaType.Urgent)
                        {
                            quota.UrgentPostsRemaining += 1;
                            refundedQuotaType = "URGENT";
                        }
                        else
                        {
                            quota.NormalPostsRemaining += 1;
                            refundedQuotaType = "NORMAL";
                        }

                        await _repository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
                        {
                            RecruiterId = job.RecruiterId,
                            PurchaseId = deduction?.PurchaseId,
                            JobId = job.Id,
                            QuotaType = refundType,
                            QuantityChange = 1,
                            Reason = RecruiterQuotaLedgerReason.JobRejectedRefund,
                            CreatedAtUtc = nowUtc
                        }, cancellationToken);

                        quotaRefunded = true;
                    }

                    // 2. Ghi nhận cảnh cáo vi phạm cho nhà tuyển dụng; đủ 5 lần tự động khóa tài khoản
                    if (job.Recruiter is not null)
                    {
                        job.Recruiter.JobRejectionWarningCount += 1;
                        warningIssued = true;
                        warningCount = job.Recruiter.JobRejectionWarningCount;

                        if (warningCount >= MaxJobRejectionWarnings
                            && job.Recruiter.User is not null
                            && job.Recruiter.User.AccountStatus != AccountStatus.Blocked)
                        {
                            lockedUser = job.Recruiter.User;
                            var previousAccountStatus = lockedUser.AccountStatus;

                            if (_authSessionService is not null)
                            {
                                await _authSessionService.IncrementUserAuthVersionAsync(lockedUser.Id, cancellationToken);
                            }

                            lockedUser.AccountStatus = AccountStatus.Blocked;
                            lockedUser.UpdatedAtUtc = nowUtc;
                            accountLocked = true;
                            accountLockReason =
                                $"Hệ thống tự động khóa tài khoản do tin tuyển dụng bị từ chối thẳng vi phạm {warningCount}/{MaxJobRejectionWarnings} lần (tin gần nhất #{job.Id} - \"{job.Title}\". Lý do: {trimmedNote}).";

                            await _repository.AddModerationActionAsync(new ModerationAction
                            {
                                ModeratorId = command.ModeratorId,
                                ReportId = null,
                                ContentType = ModerationActionContentType.User,
                                TargetId = lockedUser.Id,
                                Action = ModerationActionAction.ChangeAccountStatus,
                                Reason = accountLockReason,
                                PreviousStatus = ToAccountStatusName(previousAccountStatus),
                                NewStatus = "BLOCKED",
                                CreatedAtUtc = nowUtc
                            }, cancellationToken);
                        }
                    }
                }
            }

            job.Version = Guid.NewGuid();

            await _repository.AddModerationActionAsync(new ModerationAction
            {
                ModeratorId = command.ModeratorId,
                ReportId = null,
                ContentType = ModerationActionContentType.Job,
                TargetId = job.Id.ToString(CultureInfo.InvariantCulture),
                Action = actionEnum,
                Reason = trimmedNote,
                PreviousStatus = prevStatus.ToString(),
                NewStatus = newStatus.ToString(),
                CreatedAtUtc = nowUtc
            }, cancellationToken);

            await _unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }

        // Gửi thông báo sau khi transaction đã commit thành công
        if (_moderationNotificationService is not null)
        {
            var details = new JobModerationNotificationDetails(
                QuotaRefunded: quotaRefunded,
                RefundedQuotaType: refundedQuotaType,
                WarningCount: warningIssued ? warningCount : null,
                MaxWarnings: MaxJobRejectionWarnings,
                AccountLocked: accountLocked);

            await _moderationNotificationService.NotifyRecruiterJobModeratedAsync(
                job.RecruiterId,
                job.Id,
                job.Title,
                normalizedDecision,
                trimmedNote,
                details,
                managerId: command.ModeratorId,
                cancellationToken: cancellationToken);

            if (accountLocked && lockedUser is not null && accountLockReason is not null)
            {
                var displayName = string.IsNullOrWhiteSpace(lockedUser.FullName)
                    ? lockedUser.Username
                    : lockedUser.FullName;

                await _moderationNotificationService.NotifyUserAccountStatusChangedAsync(
                    lockedUser.Id,
                    lockedUser.Email,
                    displayName,
                    AccountStatus.Blocked,
                    accountLockReason,
                    cancellationToken);
            }
        }

        if (accountLocked && lockedUser is not null && _authSessionService is not null)
        {
            await _authSessionService.RevokeAllUserSessionsAsync(lockedUser.Id, cancellationToken);
        }

        var quotaLabel = refundedQuotaType == "URGENT" ? "tin tuyển gấp" : "tin thường";
        string message;
        if (newStatus == JobManagerModerationStatus.Approved)
        {
            message = $"Đã phê duyệt tin tuyển dụng #{job.Id} thành công.";
        }
        else if (newStatus == JobManagerModerationStatus.ChangesRequested)
        {
            message = $"Đã gửi yêu cầu chỉnh sửa cho tin tuyển dụng #{job.Id} (giữ nguyên quota để nhà tuyển dụng sửa tin).";
        }
        else if (accountLocked)
        {
            message = quotaRefunded
                ? $"Đã từ chối thẳng tin #{job.Id}, hoàn +1 lượt {quotaLabel} và ghi nhận cảnh cáo lần {warningCount}/{MaxJobRejectionWarnings}. Tài khoản nhà tuyển dụng đã bị tự động khóa."
                : $"Đã từ chối thẳng tin #{job.Id} và ghi nhận cảnh cáo lần {warningCount}/{MaxJobRejectionWarnings}. Tài khoản nhà tuyển dụng đã bị tự động khóa.";
        }
        else if (warningIssued)
        {
            message = quotaRefunded
                ? $"Đã từ chối thẳng tin #{job.Id}, hoàn +1 lượt {quotaLabel} và ghi nhận cảnh cáo lần {warningCount}/{MaxJobRejectionWarnings}."
                : $"Đã từ chối thẳng tin #{job.Id} và ghi nhận cảnh cáo lần {warningCount}/{MaxJobRejectionWarnings}.";
        }
        else
        {
            message = $"Đã gỡ / từ chối tin tuyển dụng #{job.Id}.";
        }

        return DecideJobModerationOutcome.Success(new DecideJobModerationResult(
            Id: job.Id,
            ManagerModerationStatus: job.ManagerModerationStatus.ToString(),
            Status: job.Status.ToString(),
            IsHidden: job.IsHidden,
            QuotaRefunded: quotaRefunded,
            RefundedQuotaType: refundedQuotaType,
            WarningIssued: warningIssued,
            WarningCount: warningCount,
            MaxWarnings: MaxJobRejectionWarnings,
            AccountLocked: accountLocked,
            Message: message));
    }

    private static string ToAccountStatusName(AccountStatus status) => status switch
    {
        AccountStatus.PendingVerification => "PENDING_VERIFICATION",
        AccountStatus.Active => "ACTIVE",
        AccountStatus.Suspended => "SUSPENDED",
        AccountStatus.Blocked => "BLOCKED",
        AccountStatus.Deactivated => "DEACTIVATED",
        _ => status.ToString().ToUpperInvariant()
    };
}

using System.Globalization;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Recruiters.Verification.Commands.ReviewRecruiterVerification;

public sealed record ReviewRecruiterVerificationCommand(
    long RequestId,
    string Decision,
    string? ReviewNotes = null,
    string? RejectionReason = null,
    Guid? ExpectedVersion = null
);

public sealed class ReviewRecruiterVerificationHandler(
    IRecruiterVerificationRepository verificationRepository,
    IRecruiterRepository recruiterRepository,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IModerationNotificationService? notificationService = null)
{
    public async Task<Result<RecruiterVerificationRequestDto>> HandleAsync(
        ReviewRecruiterVerificationCommand command,
        bool isManagerOrAdmin,
        CancellationToken cancellationToken = default)
    {
        var managerId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(managerId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (!isManagerOrAdmin)
            throw new AppException(ErrorCode.ManagerAccessRequired);

        var decision = (command.Decision ?? string.Empty).Trim().ToUpperInvariant();
        RecruiterVerificationStatus targetStatus = decision switch
        {
            "APPROVED" or "APPROVE" or "VERIFIED" => RecruiterVerificationStatus.Verified,
            "CHANGES_REQUESTED" or "CHANGES" => RecruiterVerificationStatus.ChangesRequested,
            "REJECTED" or "REJECT" => RecruiterVerificationStatus.Rejected,
            "REVOKED" or "REVOKE" => RecruiterVerificationStatus.Revoked,
            _ => throw new AppException(ErrorCode.RecruiterVerificationInvalidDecision)
        };

        var reasonText = string.IsNullOrWhiteSpace(command.RejectionReason)
            ? command.ReviewNotes?.Trim()
            : command.RejectionReason.Trim();

        if (targetStatus != RecruiterVerificationStatus.Verified && string.IsNullOrWhiteSpace(reasonText))
            throw new AppException(ErrorCode.RecruiterVerificationReasonRequired);

        var request = await verificationRepository.GetByIdWithDetailsAsync(command.RequestId, cancellationToken)
            ?? throw new AppException(ErrorCode.RecruiterVerificationRequestNotFound);

        if (command.ExpectedVersion.HasValue && request.Version != command.ExpectedVersion.Value)
            throw new AppException(ErrorCode.ConcurrencyConflict);

        if (targetStatus == RecruiterVerificationStatus.Revoked)
        {
            if (request.Status != RecruiterVerificationStatus.Verified)
                throw new AppException(ErrorCode.RecruiterVerificationInvalidTransition);
        }
        else if (request.Status != RecruiterVerificationStatus.PendingReview)
        {
            throw new AppException(ErrorCode.RecruiterVerificationInvalidTransition);
        }

        var recruiter = request.Recruiter
            ?? await recruiterRepository.GetByIdWithUserAsync(request.RecruiterId, cancellationToken)
            ?? throw new AppException(ErrorCode.RecruiterNotFound);

        var prevStatus = request.Status;
        var nowUtc = clock.UtcNow;

        request.Status = targetStatus;
        request.ReviewedByManagerId = managerId;
        request.ReviewedAtUtc = nowUtc;
        request.ReviewNotes = string.IsNullOrWhiteSpace(command.ReviewNotes) ? null : command.ReviewNotes.Trim();
        request.RejectionReason = targetStatus == RecruiterVerificationStatus.Verified ? null : reasonText;
        request.Version = Guid.NewGuid();

        switch (targetStatus)
        {
            case RecruiterVerificationStatus.Verified:
                recruiter.IsVerified = true;
                recruiter.VerificationStatus = RecruiterVerificationStatus.Verified;
                recruiter.EmployerType = request.EmployerType;
                recruiter.VerifiedEmployerType = request.EmployerType;
                recruiter.VerifiedTaxCode = request.EmployerType switch
                {
                    RecruiterEmployerType.Enterprise => request.EnterpriseTaxCode,
                    RecruiterEmployerType.HouseholdStore => request.HouseholdTaxCode,
                    _ => null
                };
                recruiter.VerifiedAtUtc = nowUtc;
                break;

            case RecruiterVerificationStatus.Revoked:
                recruiter.IsVerified = false;
                recruiter.VerificationStatus = RecruiterVerificationStatus.Revoked;
                recruiter.VerifiedEmployerType = null;
                recruiter.VerifiedTaxCode = null;
                break;

            case RecruiterVerificationStatus.ChangesRequested:
            case RecruiterVerificationStatus.Rejected:
                if (!recruiter.IsVerified)
                {
                    recruiter.VerificationStatus = targetStatus;
                }
                break;
        }

        // Recalculate FeaturedScore for open jobs of this recruiter when verification flips.
        if (targetStatus is RecruiterVerificationStatus.Verified or RecruiterVerificationStatus.Revoked)
        {
            var openJobs = await verificationRepository.GetOpenJobsByRecruiterIdAsync(recruiter.Id, cancellationToken);
            var weights = new FeaturedJobScoringWeights();
            foreach (var job in openJobs)
            {
                if (!JobPublicationRules.IsPublic(job, nowUtc)) continue;
                job.FeaturedScore = FeaturedJobScoring.Compute(
                    new FeaturedJobScoringInput(
                        job.Urgent,
                        job.CreatedAtUtc,
                        ValidApplicationCount: 0,
                        SaveCount: 0,
                        ViewCount: job.ViewCount,
                        HasAvailableShift: true,
                        RecruiterIsVerified: recruiter.IsVerified,
                        ConfirmedReportCount: 0,
                        PendingReportCount: 0),
                    nowUtc,
                    weights);
                job.FeaturedScoreUpdatedAtUtc = nowUtc;
            }
        }

        var actionEnum = targetStatus == RecruiterVerificationStatus.Verified
            ? ModerationActionAction.Approve
            : ModerationActionAction.Reject;

        await verificationRepository.AddModerationActionAsync(new ModerationAction
        {
            ModeratorId = managerId,
            ReportId = null,
            ContentType = ModerationActionContentType.User,
            TargetId = recruiter.Id,
            Action = actionEnum,
            Reason = $"[Xác minh NTD #{request.Id} - {RecruiterVerificationRules.ToEmployerTypeCode(request.EmployerType)}] {reasonText ?? command.ReviewNotes?.Trim() ?? "Đã phê duyệt"}",
            PreviousStatus = RecruiterVerificationRules.ToStatusCode(prevStatus),
            NewStatus = RecruiterVerificationRules.ToStatusCode(targetStatus),
            CreatedAtUtc = nowUtc
        }, cancellationToken);

        await recruiterRepository.UpdateAsync(recruiter, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (notificationService is not null)
        {
            await notificationService.NotifyRecruiterVerificationReviewedAsync(
                recruiter.Id,
                request.Id,
                targetStatus,
                request.EmployerType,
                reasonText,
                managerId,
                cancellationToken);
        }

        return Result<RecruiterVerificationRequestDto>.Success(RecruiterVerificationMapping.ToDto(request));
    }
}

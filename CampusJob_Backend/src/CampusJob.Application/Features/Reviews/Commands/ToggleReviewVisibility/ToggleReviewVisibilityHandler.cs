using System.Globalization;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Logging;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Reviews.Commands.ToggleReviewVisibility;

public sealed class ToggleReviewVisibilityHandler(
    IReviewRepository reviews,
    IModerationRepository moderation,
    IUnitOfWork unitOfWork,
    ISystemAudit? audit = null)
{
    private const int MinHideReasonLength = 5;
    private const int MaxReasonLength = 500;

    public async Task<Result<ReviewDto>> HandleAsync(
        ToggleReviewVisibilityCommand command,
        string moderatorId,
        bool canModerate,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(moderatorId);
        if (!canModerate)
            throw new AppException(ErrorCode.ReviewForbidden);
        if (command.ReviewId <= 0)
            throw new AppException(ErrorCode.ReviewNotFound);

        var trimmedReason = command.Reason?.Trim();
        if (command.IsHidden)
        {
            if (string.IsNullOrWhiteSpace(trimmedReason)
                || trimmedReason.Length < MinHideReasonLength
                || trimmedReason.Length > MaxReasonLength)
            {
                throw new AppException(ErrorCode.ReviewModerationReasonRequired);
            }
        }
        else if (!string.IsNullOrEmpty(trimmedReason) && trimmedReason.Length > MaxReasonLength)
        {
            throw new AppException(ErrorCode.ReviewModerationReasonTooLong);
        }

        var review = await reviews.GetByIdAsync(command.ReviewId, cancellationToken)
            ?? throw new AppException(ErrorCode.ReviewNotFound);

        // Idempotent guard: avoid duplicate moderation_actions and system_logs when status is unchanged.
        if (review.IsHidden == command.IsHidden)
        {
            var existingDto = await reviews.GetReviewDtoByIdAsync(review.Id, cancellationToken)
                ?? MapFallbackDto(review);
            return Result<ReviewDto>.Success(existingDto);
        }

        var previousStatus = review.IsHidden ? "HIDDEN" : "VISIBLE";
        var newStatus = command.IsHidden ? "HIDDEN" : "VISIBLE";
        var actionType = command.IsHidden ? ModerationActionAction.Hide : ModerationActionAction.Show;
        var persistedReason = string.IsNullOrWhiteSpace(trimmedReason) ? null : trimmedReason;

        review.IsHidden = command.IsHidden;

        var moderationAction = new ModerationAction
        {
            ModeratorId = moderatorId,
            ContentType = ModerationActionContentType.Review,
            TargetId = review.Id.ToString(CultureInfo.InvariantCulture),
            Action = actionType,
            Reason = persistedReason,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            CreatedAtUtc = DateTime.UtcNow
        };

        await moderation.CreateModerationActionAsync(moderationAction, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (audit is not null)
        {
            var metadata = (AuditLog.Current ?? new AuditMetadata(Source: "Application")) with
            {
                ActorId = moderatorId,
                Reason = persistedReason
            };

            var log = AuditLog.Create(
                eventType: "REVIEW_VISIBILITY_CHANGED",
                message: command.IsHidden
                    ? $"Quản lý ẩn đánh giá #{review.Id}."
                    : $"Quản lý hiển thị lại đánh giá #{review.Id}.",
                details: new
                {
                    reviewId = review.Id,
                    applicationId = review.ApplicationId,
                    jobId = review.Application?.JobId ?? 0,
                    action = actionType.ToString().ToUpperInvariant(),
                    previousStatus,
                    newStatus,
                    reason = persistedReason,
                    moderationActionId = moderationAction.Id
                },
                category: SystemLogCategory.DataChange,
                level: SystemLogLevel.Information,
                metadata: metadata);

            await audit.WriteAsync(log, cancellationToken);
        }

        var updatedDto = await reviews.GetReviewDtoByIdAsync(review.Id, cancellationToken)
            ?? MapFallbackDto(review);
        return Result<ReviewDto>.Success(updatedDto);
    }

    private static ReviewDto MapFallbackDto(Review review) => new()
    {
        Id = review.Id,
        ApplicationId = review.ApplicationId,
        JobId = review.Application?.JobId ?? 0,
        JobTitle = review.Application?.Job?.Title ?? string.Empty,
        RecruiterId = review.RecruiterId,
        JobSeekerId = review.JobSeekerId,
        Rating = review.Rating,
        Comment = review.Comment,
        IsHidden = review.IsHidden,
        CreatedAtUtc = review.CreatedAtUtc
    };
}

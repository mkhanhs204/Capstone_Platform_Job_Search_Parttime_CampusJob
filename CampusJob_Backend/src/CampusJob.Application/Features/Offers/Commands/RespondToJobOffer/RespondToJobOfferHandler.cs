using System.Text.Json;
using CampusJob.Application.Features.Notifications;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.Extensions.Logging;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;

public class RespondToJobOfferHandler(IApplicationRepository applications, ICurrentUser currentUser,
    IUserRepository users, IUnitOfWork unitOfWork, IClock clock, ILogger<RespondToJobOfferHandler> logger)
{
    public Task<Result<OfferResponseDto>> ConfirmAsync(long id, string? impactVersion, CancellationToken cancellationToken = default)
        => RespondAsync(id, true, impactVersion, cancellationToken);
    public Task<Result<OfferResponseDto>> DeclineAsync(long id, CancellationToken cancellationToken = default)
        => RespondAsync(id, false, null, cancellationToken);

    private async Task<Result<OfferResponseDto>> RespondAsync(long id, bool confirm, string? version, CancellationToken cancellationToken)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner)) throw new AppException(ErrorCode.AuthenticationRequired);
        var user = await users.GetByIdWithRoleAsync(owner, cancellationToken);
        if (user is null || user.AccountStatus != AccountStatus.Active) throw new AppException(ErrorCode.AccountBlockedOrInactive);
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var snapshot = await applications.GetSeekerOfferMutationSnapshotAsync(owner, id, cancellationToken);
            var selected = snapshot.Applications.SingleOrDefault(item => item.Id == id && item.JobSeekerId == owner)
                ?? throw new AppException(ErrorCode.ApplicationNotFound);
            if (!OfferImpactCalculator.HasOfferEvidence(selected)) throw new AppException(ErrorCode.ApplicationNotFound);
            var target = confirm ? ApplicationStatus.Confirmed : ApplicationStatus.Declined;
            var reason = confirm ? "OFFER_CONFIRMED" : "OFFER_DECLINED";
            // A retry after a committed response remains successful even after the deadline.
            if (selected.Status == target && selected.StatusReason == reason && selected.RespondedAtUtc.HasValue &&
                (!confirm || selected.ConfirmedAtUtc.HasValue))
            {
                await unitOfWork.CommitTransactionAsync(cancellationToken);
                return Result<OfferResponseDto>.Success(ToDto(selected, true, []));
            }
            if (selected.Status != ApplicationStatus.Offered) throw new AppException(ErrorCode.ApplicationInvalidStateTransition);
            var now = clock.UtcNow;
            var window = OfferDeadlinePolicy.Evaluate(selected, now);
            if (!window.HasValidOfferTerms || selected.OfferedAtUtc > now) throw new AppException(ErrorCode.OfferTermsInvalid);
            if (!window.CanRespond) throw new AppException(ErrorCode.OfferResponseExpired);
            var impact = OfferImpactCalculator.Calculate(selected, snapshot.Applications, now);
            if (confirm)
            {
                if (!JobPublicationRules.CanConfirmOffer(selected.Job, now))
                    throw new AppException(ErrorCode.JobNoLongerAcceptingOffers);
                if (version is null || version.Length != 64 || !version.All(Uri.IsHexDigit))
                    throw new AppException(ErrorCode.OfferImpactVersionRequired);
                if (!string.Equals(version, impact.ImpactVersion, StringComparison.Ordinal)) throw new AppException(ErrorCode.OfferImpactChanged);
                if (impact.BlockingConfirmedApplications.Count > 0) throw new AppException(ErrorCode.ApplicationConfirmedShiftConflict);
                var capacity = snapshot.Capacity(selected, now);
                // The existing OFFERED reservation becomes CONFIRMED; it does not consume a second seat.
                if (capacity.Confirmed + capacity.Offered > (selected.JobRecurringShift?.Vacancies ?? selected.JobTimeSlot?.Vacancies ?? selected.Job.Vacancies)) throw new AppException(ErrorCode.ShiftVacanciesFull);
            }
            await TransitionAsync(selected, target, reason, owner, now, cancellationToken);
            selected.RespondedAtUtc = now;
            if (confirm) selected.ConfirmedAtUtc = now;
            var affected = new List<long>();
            if (confirm)
            {
                foreach (var item in impact.AffectedApplications)
                {
                    var other = snapshot.Applications.Single(row => row.Id == item.ApplicationId);
                    await TransitionAsync(other, item.ResultingStatus!.Value,
                        other.Status == ApplicationStatus.Pending ? "AUTO_WITHDRAWN_CONFLICT" : "AUTO_CANCELLED_CONFLICT",
                        owner, now, cancellationToken);
                    affected.Add(other.Id);
                }
            }
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<OfferResponseDto>.Success(ToDto(selected, false, affected));
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { logger.LogError(error, "Offer response rollback failed."); }
            throw;
        }
    }

    private async Task TransitionAsync(JobApplication item, ApplicationStatus next, string reason, string owner,
        DateTime now, CancellationToken cancellationToken)
    {
        var previous = item.Status.ToString().ToUpperInvariant();
        ApplicationTransitions.Apply(item, next, now);
        item.StatusReason = reason;
        await applications.UpdateAsync(item, cancellationToken);
        await applications.AddStatusHistoryAsync(new ApplicationStatusHistory
        {
            ApplicationId = item.Id, ActorUserId = owner, OldStatus = previous,
            NewStatus = next == ApplicationStatus.CancelledConflict ? "CANCELLED_CONFLICT" : next.ToString().ToUpperInvariant(), ReasonCode = reason, CreatedAtUtc = now
        }, cancellationToken);
        var recipient = item.Job.RecruiterId;
        if (!string.IsNullOrWhiteSpace(recipient) && !string.Equals(recipient, owner, StringComparison.Ordinal))
        {
            var (title, content) = reason switch
            {
                "OFFER_CONFIRMED" => (
                    "Ứng viên đã xác nhận nhận việc",
                    $"Ứng viên đã xác nhận lời mời nhận việc cho công việc '{item.Job.Title}'."
                ),
                "OFFER_DECLINED" => (
                    "Ứng viên đã từ chối lời mời nhận việc",
                    $"Ứng viên đã từ chối lời mời nhận việc cho công việc '{item.Job.Title}'."
                ),
                "AUTO_WITHDRAWN_CONFLICT" => (
                    "Đơn ứng tuyển tự động rút do trùng lịch",
                    $"Đơn ứng tuyển cho công việc '{item.Job.Title}' đã tự động được rút do ứng viên xác nhận một ca làm việc trùng lịch khác."
                ),
                "AUTO_CANCELLED_CONFLICT" => (
                    "Lời mời nhận việc tự động hủy do trùng lịch",
                    $"Lời mời nhận việc cho công việc '{item.Job.Title}' đã tự động bị hủy do ứng viên xác nhận một ca làm việc trùng lịch khác."
                ),
                _ => (
                    "Cập nhật lời mời nhận việc",
                    $"Đơn ứng tuyển công việc '{item.Job.Title}' đã được cập nhật."
                )
            };

            await applications.AddNotificationWithOutboxAsync(new Notification
            {
                UserId = recipient, NotificationType = reason, Title = title,
                Content = content, CreatedAtUtc = now
            }, new NotificationOutbox
            {
                EventKey = $"OFFER_RESPONSE:{item.Id}:{next}:{recipient}", EventType = reason, RecipientUserId = recipient,
                ApplicationId = item.Id, Payload = JsonSerializer.Serialize(new { applicationId = item.Id, jobId = item.JobId,
                    targetUrl = ApplicationNotificationLinks.Candidate(item.JobId, item.Id),
                    jobTimeSlotId = item.JobTimeSlotId, status = next.ToString(), reason }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending, CreatedAtUtc = now
            }, cancellationToken);
        }
    }

    private static OfferResponseDto ToDto(JobApplication item, bool replay, IReadOnlyList<long> affected)
        => new(item.Id, item.Status, item.RespondedAtUtc, item.ConfirmedAtUtc, replay, affected);
}

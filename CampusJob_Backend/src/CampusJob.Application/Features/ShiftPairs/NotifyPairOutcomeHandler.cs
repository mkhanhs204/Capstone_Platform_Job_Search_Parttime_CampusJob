using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.ShiftPairs;

/// <summary>Báo cho ứng viên khi một ca trong cặp không thành. Không đổi trạng thái đơn nào.</summary>
public class NotifyPairOutcomeHandler(
    IApplicationRepository applications,
    IShiftPairRepository pairs,
    IUnitOfWork unitOfWork,
    IClock clock,
    ILogger<NotifyPairOutcomeHandler> logger)
{
    public const string PrimaryEndedType = "PAIR_PRIMARY_ENDED";
    public const string SecondaryEndedType = "PAIR_SECONDARY_ENDED";

    public async Task<Result<int>> HandleAsync(ShiftPairScanRow row, CancellationToken cancellationToken = default)
    {
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            // Mã 0 chỉ lấy đơn còn mở; lời gọi này khóa ứng viên như mọi luồng ghi đơn.
            await applications.GetSeekerOfferMutationSnapshotAsync(row.JobSeekerId, 0, cancellationToken);
            var own = await applications.GetSeekerApplicationsAsync(row.JobSeekerId, cancellationToken);
            var pair = await pairs.GetOwnedAsync(row.PairId, row.JobSeekerId, cancellationToken);
            var first = own.FirstOrDefault(x => x.Id == pair?.PrimaryApplicationId);
            var second = own.FirstOrDefault(x => x.Id == pair?.SecondaryApplicationId);
            if (pair is null || first is null || second is null)
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<int>.Success(0);
            }

            var now = clock.UtcNow;
            var sent = 0;
            var firstEnded = ShiftPairRules.IsEnded(first.Status);
            var secondEnded = ShiftPairRules.IsEnded(second.Status);

            if (firstEnded && pair.PrimaryOutcomeNotifiedAtUtc is null)
            {
                pair.PrimaryOutcomeNotifiedAtUtc = now;
                // Điểm xuất phát của ca 2 đã đổi khi không còn ca 1.
                pair.SecondaryLeaveAtUtc = null;
                pair.UpdatedAtUtc = now;
                if (ShiftPairRules.IsOpen(second.Status))
                {
                    var content = second.Status == ApplicationStatus.Confirmed
                        ? $"Ca 1 '{first.Job.Title}' không thành. Ca 2 '{second.Job.Title}' vẫn còn hiệu lực, bạn vẫn cần đi làm."
                        : $"Ca 1 '{first.Job.Title}' không thành. Bạn muốn giữ hay bỏ ca 2 '{second.Job.Title}'?";
                    var link = second.Status == ApplicationStatus.Offered
                        ? ApplicationNotificationLinks.Offer(second.Id)
                        : ApplicationNotificationLinks.ApplicationDetail(second.Id);
                    await SendAsync(pair, second, PrimaryEndedType, "Ca 1 trong cặp không thành", content, link, now, cancellationToken);
                    sent++;
                }
            }

            if (secondEnded && pair.SecondaryOutcomeNotifiedAtUtc is null)
            {
                pair.SecondaryOutcomeNotifiedAtUtc = now;
                pair.UpdatedAtUtc = now;
                // Ca 2 do chính ứng viên bỏ thì không cần báo lại; cả hai không thành thì cũng vậy.
                var selfInitiated = second.Status is ApplicationStatus.Declined or ApplicationStatus.Withdrawn;
                if (!firstEnded && !selfInitiated)
                {
                    var content = $"Ca 2 '{second.Job.Title}' không thành. Ca 1 '{first.Job.Title}' không thay đổi.";
                    await SendAsync(pair, second, SecondaryEndedType, "Ca 2 trong cặp không thành", content,
                        JourneyLink(first), now, cancellationToken);
                    sent++;
                }
            }

            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<int>.Success(sent);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { logger.LogError(error, "Shift pair outcome rollback failed for pair {PairId}.", row.PairId); }
            throw;
        }
    }

    private Task SendAsync(ShiftPair pair, JobApplication application, string eventType, string title, string content,
        string targetUrl, DateTime now, CancellationToken cancellationToken) =>
        applications.AddNotificationWithOutboxAsync(new Notification
        {
            UserId = pair.JobSeekerId,
            NotificationType = eventType,
            Title = title,
            Content = content,
            CreatedAtUtc = now
        }, new NotificationOutbox
        {
            EventKey = $"{eventType}:{pair.Id}",
            EventType = eventType,
            RecipientUserId = pair.JobSeekerId,
            ApplicationId = application.Id,
            Payload = JsonSerializer.Serialize(new { applicationId = application.Id, jobId = application.JobId, targetUrl }),
            DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
            CreatedAtUtc = now
        }, cancellationToken);

    /// <summary>Mở lại hành trình của ca 1 để tìm ca 2 khác. Không mang tọa độ.</summary>
    private static string JourneyLink(JobApplication first) =>
        $"/jobs?view=map&journeyJob={first.JobId}" + (first.JobTimeSlotId is { } slot
            ? $"&journeyShift=slot:{slot}"
            : first.JobRecurringShiftId is { } group ? $"&journeyShift=recurring:{group}" : string.Empty);
}

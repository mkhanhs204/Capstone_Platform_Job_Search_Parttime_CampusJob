using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Offers.Commands.SendOfferReminder;

public sealed record SendOfferReminderCommand(long ApplicationId, string JobSeekerId);

/// <summary>Nhắc ứng viên trước hạn lời mời. Không đổi trạng thái đơn.</summary>
public class SendOfferReminderHandler(IApplicationRepository applications, IShiftPairRepository pairs,
    IUnitOfWork unitOfWork, IClock clock, ILogger<SendOfferReminderHandler> logger)
{
    public const string NotificationType = "JOB_OFFER_REMINDER";
    public const string EventType = "OFFER_REMINDER";
    public const string Title = "Sắp hết hạn trả lời lời mời";

    public async Task<Result<bool>> HandleAsync(SendOfferReminderCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.ApplicationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.JobSeekerId);
        cancellationToken.ThrowIfCancellationRequested();
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var snapshot = await applications.GetSeekerOfferMutationSnapshotAsync(
                command.JobSeekerId, command.ApplicationId, cancellationToken);
            var item = snapshot.Applications.SingleOrDefault(
                row => row.Id == command.ApplicationId && row.JobSeekerId == command.JobSeekerId);
            var now = clock.UtcNow; // Đọc sau khi đã chờ khóa, cùng luật với xác nhận/từ chối.

            var window = item is { Status: ApplicationStatus.Offered } ? OfferDeadlinePolicy.Evaluate(item, now) : null;
            OfferReminder? reminder = null;
            var byLeaveTime = false;
            if (window is { CanRespond: true, EffectiveDeadlineUtc: { } offerDeadline })
            {
                var own = await pairs.GetByApplicationAsync(item!.Id, item.JobSeekerId, cancellationToken);
                var (remind, leave) = OfferReminderPolicy.ResolvePairing(own.Select(pair => new ReminderPair(
                    pair.PrimaryApplicationId == item.Id,
                    // Ảnh chụp chỉ gồm đơn còn mở, nên ca 1 không có mặt nghĩa là đã đóng.
                    snapshot.Applications.FirstOrDefault(row => row.Id == pair.PrimaryApplicationId)?.Status
                        ?? ApplicationStatus.Rejected,
                    Utc(pair.PrimaryLeaveAtUtc),
                    Utc(pair.SecondaryLeaveAtUtc),
                    pair.SecondaryReminderEnabled)).ToArray());
                var offeredAt = DateTime.SpecifyKind(item.OfferedAtUtc!.Value, DateTimeKind.Utc);
                var deadline = OfferReminderPolicy.ResolveDeadline(offeredAt, offerDeadline, leave);
                byLeaveTime = deadline != offerDeadline;
                reminder = remind ? OfferReminderPolicy.GetDue(offeredAt, deadline, now, offerDeadline) : null;
            }
            var eventKey = reminder is null ? null : OfferReminderPolicy.BuildEventKey(command.ApplicationId, reminder);

            // Mọi luồng ghi đều khóa ứng viên trước nên kiểm tra khóa trùng ở đây là an toàn.
            if (eventKey is null || await applications.HasOutboxEventAsync(eventKey, cancellationToken))
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<bool>.Success(false);
            }

            var local = VietnamTimeHelper.ToVietnamTime(reminder!.DeadlineUtc);
            await applications.AddNotificationWithOutboxAsync(new Notification
            {
                UserId = item!.JobSeekerId,
                NotificationType = NotificationType,
                Title = Title,
                Content = !byLeaveTime
                    ? $"Bạn cần trả lời lời mời '{item.Job.Title}' trước {local:HH':'mm} ngày {local:dd'/'MM}. " +
                      "Quá giờ, lời mời sẽ tự hết hạn."
                    : now < reminder.DeadlineUtc
                        ? $"Bạn cần trả lời lời mời '{item.Job.Title}' trước {local:HH':'mm} để kịp xuất phát."
                        : $"Đã đến giờ xuất phát cho '{item.Job.Title}' mà bạn chưa trả lời lời mời.",
                CreatedAtUtc = now
            }, new NotificationOutbox
            {
                EventKey = eventKey,
                EventType = EventType,
                RecipientUserId = item.JobSeekerId,
                ApplicationId = item.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = item.Id,
                    jobId = item.JobId,
                    targetUrl = ApplicationNotificationLinks.Offer(item.Id),
                    deadlineUtc = reminder.DeadlineUtc,
                    mark = reminder.Mark.ToString()
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = now
            }, cancellationToken);

            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<bool>.Success(true);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { logger.LogError(error, "Offer reminder rollback failed for application {ApplicationId}.", command.ApplicationId); }
            throw;
        }
    }

    private static DateTime? Utc(DateTime? value) =>
        value is { } time ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : null;
}

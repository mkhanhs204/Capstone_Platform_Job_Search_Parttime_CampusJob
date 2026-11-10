using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Notifications;

public static class NotificationDispatchPolicy
{
    public const int MaxAttempts = 4; // Initial delivery plus retries after 1, 5 and 15 minutes.

    public static bool IsEligible(NotificationOutbox row, DateTime now) => row.PayloadVersion == NotificationOutboxEvent.CurrentVersion
        && (row.DeliveryStatus switch
        {
            NotificationOutboxDeliveryStatus.Pending => row.NextAttemptAtUtc is null || row.NextAttemptAtUtc <= now,
            NotificationOutboxDeliveryStatus.Failed => row.NextAttemptAtUtc is not null && row.NextAttemptAtUtc <= now,
            NotificationOutboxDeliveryStatus.Processing => row.ClaimedUntilUtc is null || row.ClaimedUntilUtc <= now,
            _ => false
        });

    public static void Fail(NotificationOutbox row, DateTime now, string safeCode, bool retryable, int maxAttempts = MaxAttempts)
    {
        row.DeliveryStatus = NotificationOutboxDeliveryStatus.Failed;
        row.LastError = safeCode;
        row.ClaimToken = null;
        row.ClaimedUntilUtc = null;
        row.NextAttemptAtUtc = retryable && row.AttemptCount < maxAttempts ? row.AttemptCount switch
        {
            1 => now.AddMinutes(1),
            2 => now.AddMinutes(5),
            3 => now.AddMinutes(15),
            _ => now.AddMinutes(15)
        } : null;
    }
}

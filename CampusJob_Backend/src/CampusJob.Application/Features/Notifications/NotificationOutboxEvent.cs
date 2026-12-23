using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Notifications;

/// <summary>Versioned display snapshot plus the existing producer-specific JSON payload.</summary>
public static class NotificationOutboxEvent
{
    public const int CurrentVersion = 1;
    public const string LegacyReviewRequired = "LEGACY_OUTBOX_REQUIRES_REVIEW";

    public static void Bind(Notification notification, NotificationOutbox outbox)
    {
        Validate(notification, outbox);
        notification.SourceEventKey = outbox.EventKey;
        notification.SourceEventType = outbox.EventType;
        notification.SourceApplicationId = outbox.ApplicationId;
        notification.Payload ??= outbox.Payload;
        outbox.Notification = notification;
        outbox.NotificationId = notification.Id > 0 ? notification.Id : null;
        outbox.PayloadVersion = CurrentVersion;
        outbox.NotificationType = notification.NotificationType;
        outbox.Title = notification.Title;
        outbox.Content = notification.Content;
    }

    public static void Validate(Notification notification, NotificationOutbox outbox)
    {
        if (string.IsNullOrWhiteSpace(outbox.EventKey) || outbox.EventKey.Length > 160
            || string.IsNullOrWhiteSpace(outbox.EventType) || outbox.EventType.Length > 80
            || string.IsNullOrWhiteSpace(outbox.RecipientUserId) || outbox.RecipientUserId.Length > 50
            || !string.Equals(notification.UserId, outbox.RecipientUserId, StringComparison.Ordinal)
            || notification.SourceEventKey is not null && notification.SourceEventKey != outbox.EventKey
            || !ValidDisplay(notification.NotificationType, notification.Title, notification.Content)
            || outbox.ApplicationId is <= 0 || outbox.DeliveryStatus != NotificationOutboxDeliveryStatus.Pending
            || outbox.AttemptCount != 0 || outbox.DeliveredAtUtc is not null
            || outbox.ClaimToken is not null || outbox.ClaimedUntilUtc is not null)
            throw new AppException(ErrorCode.NotificationEventInvalid);
        if (ReadPayload(outbox.Payload).TryGetProperty(AcceptedDevices, out _))
            throw new AppException(ErrorCode.NotificationEventInvalid);
    }

    public static RealtimeNotificationEvent ToRealtimeEvent(NotificationOutbox outbox) => ToRealtimeEvent(outbox, out _);

    // Outbox-only checkpoint. Never expose device identifiers in inbox, SignalR or FCM data.
    internal const string AcceptedDevices = "_acceptedDeviceIds";

    internal static RealtimeNotificationEvent ToRealtimeEvent(NotificationOutbox outbox, out IReadOnlyList<long>? acceptedDevices)
    {
        acceptedDevices = null;
        if (outbox.PayloadVersion != CurrentVersion || outbox.NotificationId is not > 0
            || string.IsNullOrWhiteSpace(outbox.EventKey)
            || outbox.Notification is not null && (outbox.Notification.UserId != outbox.RecipientUserId
                || outbox.Notification.SourceEventKey != outbox.EventKey)
            || !ValidDisplay(outbox.NotificationType, outbox.Title, outbox.Content))
            throw new AppException(ErrorCode.NotificationOutboxNotDispatchable);
        // MySQL DATETIME values have no Kind; all event timestamps are stored in UTC.
        var timestamp = DateTime.SpecifyKind(outbox.CreatedAtUtc, DateTimeKind.Utc);
        var payload = ReadPayload(outbox.Payload);
        if (payload.TryGetProperty(AcceptedDevices, out var ids))
        {
            if (ids.ValueKind != JsonValueKind.Array ||
                ids.EnumerateArray().Any(id => id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out var value) || value <= 0))
                throw new AppException(ErrorCode.NotificationEventInvalid);
            acceptedDevices = ids.EnumerateArray().Select(id => id.GetInt64()).ToArray();
            var fields = payload.Deserialize<Dictionary<string, JsonElement>>()!;
            fields.Remove(AcceptedDevices);
            payload = JsonSerializer.SerializeToElement(fields);
        }
        return new($"notification:{outbox.NotificationId.Value}", outbox.NotificationId.Value,
            outbox.NotificationType!, outbox.Title!, outbox.Content!, timestamp, payload);
    }

    private static bool ValidDisplay(string? type, string? title, string? content) =>
        !string.IsNullOrWhiteSpace(type) && type.Length <= 50
        && !string.IsNullOrWhiteSpace(title) && title.Length <= 255
        && !string.IsNullOrWhiteSpace(content);

    private static JsonElement ReadPayload(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new AppException(ErrorCode.NotificationEventInvalid);
            return document.RootElement.Clone();
        }
        catch (JsonException) { throw new AppException(ErrorCode.NotificationEventInvalid); }
        catch (ArgumentNullException) { throw new AppException(ErrorCode.NotificationEventInvalid); }
    }
}

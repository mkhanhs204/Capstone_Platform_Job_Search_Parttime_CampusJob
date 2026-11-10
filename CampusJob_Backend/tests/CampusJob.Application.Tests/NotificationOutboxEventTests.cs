using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public sealed class NotificationOutboxEventTests
{
    private static readonly DateTime Now = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static (Notification Notice, NotificationOutbox Outbox) Event() => (new()
    {
        UserId = "owner", NotificationType = "SHIFT_COMPLETED", Title = "Original title", Content = "Original content", CreatedAtUtc = Now
    }, new()
    {
        EventKey = "APP_STATUS:12:COMPLETED", EventType = "APPLICATION_COMPLETED", RecipientUserId = "owner",
        ApplicationId = 12, Payload = "{\"applicationId\":12,\"autoCompleted\":true}", CreatedAtUtc = Now
    });

    [Fact]
    public void BindPreservesProducerPayloadAndLinksNewNotification()
    {
        var (notice, outbox) = Event();
        var originalPayload = outbox.Payload;
        NotificationOutboxEvent.Bind(notice, outbox);
        Assert.Same(notice, outbox.Notification);
        Assert.Equal(outbox.EventKey, notice.SourceEventKey);
        Assert.Equal(outbox.EventType, notice.SourceEventType);
        Assert.Equal(12, notice.SourceApplicationId);
        Assert.Equal(1, outbox.PayloadVersion);
        Assert.Equal(originalPayload, outbox.Payload);
        Assert.Null(outbox.NotificationId);
        Assert.Null(outbox.ClaimToken);
        Assert.Null(outbox.ClaimedUntilUtc);
        Assert.Equal(0, outbox.AttemptCount);
    }

    [Fact]
    public void SnapshotAndIdentityRemainStableAfterInboxContentChanges()
    {
        var (notice, outbox) = Event();
        NotificationOutboxEvent.Bind(notice, outbox);
        notice.Id = 42; outbox.NotificationId = 42;
        notice.Title = "Edited"; notice.Content = "Edited content";
        var first = NotificationOutboxEvent.ToRealtimeEvent(outbox);
        var second = NotificationOutboxEvent.ToRealtimeEvent(outbox);
        Assert.Equal("notification:42", first.EventId);
        Assert.Equal(first.EventId, second.EventId);
        Assert.Equal("Original title", first.Title);
        Assert.Equal("Original content", first.Message);
        Assert.Equal("SHIFT_COMPLETED", first.NotificationType);
        Assert.Equal(Now, first.Timestamp);
        // JsonElement must remain usable after its source JsonDocument has been disposed.
        Assert.True(((JsonElement)first.Payload!).GetProperty("autoCompleted").GetBoolean());
        Assert.Contains("applicationId", JsonSerializer.Serialize(first));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    public void InvalidPayloadCannotProduceAnEvent(string payload)
    {
        var (notice, outbox) = Event(); outbox.Payload = payload;
        var error = Assert.Throws<AppException>(() => NotificationOutboxEvent.Bind(notice, outbox));
        Assert.Same(ErrorCode.NotificationEventInvalid, error.ErrorCode);
        Assert.Null(notice.SourceEventKey);
    }

    [Theory]
    [InlineData("recipient")]
    [InlineData("key")]
    [InlineData("type")]
    [InlineData("title")]
    [InlineData("content")]
    [InlineData("application")]
    [InlineData("notification-type")]
    [InlineData("source-key")]
    [InlineData("attempt")]
    [InlineData("claim")]
    [InlineData("delivered")]
    [InlineData("status")]
    public void InvalidProducerDataIsRejected(string field)
    {
        var (notice, outbox) = Event();
        switch (field)
        {
            case "recipient": notice.UserId = "another-owner"; break;
            case "key": outbox.EventKey = new('x', 161); break;
            case "type": outbox.EventType = new('x', 81); break;
            case "title": notice.Title = new('x', 256); break;
            case "content": notice.Content = " "; break;
            case "application": outbox.ApplicationId = 0; break;
            case "notification-type": notice.NotificationType = new('x', 51); break;
            case "source-key": notice.SourceEventKey = "different"; break;
            case "attempt": outbox.AttemptCount = 1; break;
            case "claim": outbox.ClaimToken = "worker"; break;
            case "delivered": outbox.DeliveredAtUtc = Now; break;
            case "status": outbox.DeliveryStatus = NotificationOutboxDeliveryStatus.Sent; break;
        }
        Assert.Same(ErrorCode.NotificationEventInvalid,
            Assert.Throws<AppException>(() => NotificationOutboxEvent.Bind(notice, outbox)).ErrorCode);
    }

    [Theory]
    [InlineData(0, 42)]
    [InlineData(2, 42)]
    [InlineData(1, 0)]
    public void LegacyOrUnlinkedRowsAreNotDispatchable(int version, long id)
    {
        var (notice, outbox) = Event(); NotificationOutboxEvent.Bind(notice, outbox);
        outbox.PayloadVersion = version; outbox.NotificationId = id;
        Assert.Same(ErrorCode.NotificationOutboxNotDispatchable,
            Assert.Throws<AppException>(() => NotificationOutboxEvent.ToRealtimeEvent(outbox)).ErrorCode);
    }

    [Fact]
    public void LoadedNotificationMustBelongToTheEventRecipient()
    {
        var (notice, outbox) = Event(); NotificationOutboxEvent.Bind(notice, outbox);
        outbox.NotificationId = 42; notice.UserId = "another-owner";
        Assert.Throws<AppException>(() => NotificationOutboxEvent.ToRealtimeEvent(outbox));
    }

    [Fact]
    public void MysqlDatetimeSnapshotIsPublishedWithAnExplicitUtcTimestamp()
    {
        var (notice, outbox) = Event(); NotificationOutboxEvent.Bind(notice, outbox);
        outbox.NotificationId = 42;
        outbox.CreatedAtUtc = DateTime.SpecifyKind(Now, DateTimeKind.Unspecified);
        Assert.Equal(DateTimeKind.Utc, NotificationOutboxEvent.ToRealtimeEvent(outbox).Timestamp.Kind);
        Assert.Equal(Now, NotificationOutboxEvent.ToRealtimeEvent(outbox).Timestamp);
    }
}

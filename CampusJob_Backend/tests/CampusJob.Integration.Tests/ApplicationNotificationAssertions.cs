using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

internal static class ApplicationNotificationAssertions
{
    // Applying already notifies the recruiter. Check the complete set for this application,
    // including the inbox link, so an extra or misdirected event cannot pass a count check.
    public static async Task<NotificationOutbox[]> PendingAsync(
        CampusJobDbContext db, long id, string recruiter,
        params (string EventType, string Recipient)[] subsequent)
    {
        var events = await db.NotificationOutboxes.AsNoTracking().Where(x => x.ApplicationId == id).ToArrayAsync();
        var inbox = await db.Notifications.AsNoTracking().Where(x => x.SourceApplicationId == id).ToArrayAsync();
        var expected = subsequent.Prepend(("NEW_APPLICATION", recruiter)).ToArray();
        Assert.Equal(expected.Length, events.Length);
        Assert.Equal(expected.Length, inbox.Length);
        foreach (var (type, recipient) in expected)
        {
            var row = Assert.Single(events, x => x.EventType == type && x.RecipientUserId == recipient);
            Assert.Equal(NotificationOutboxDeliveryStatus.Pending, row.DeliveryStatus);
            var notice = Assert.Single(inbox, x => x.Id == row.NotificationId);
            Assert.Equal(recipient, notice.UserId);
            Assert.Equal(type, notice.SourceEventType);
            Assert.Equal(row.EventKey, notice.SourceEventKey);
        }
        return events;
    }
}

using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.MarkNotificationAsRead;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Application.Features.Notifications.Queries.GetNotificationDispatchCandidates;
using CampusJob.Application.Features.Notifications.Queries.GetNotifications;
using CampusJob.Application.Features.Notifications.Queries.GetUnreadNotificationCount;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlTheory]
    [InlineData("offer", ApplicationStatus.Offered, 2)]
    [InlineData("confirm", ApplicationStatus.Confirmed, 3)]
    [InlineData("decline", ApplicationStatus.Declined, 3)]
    [InlineData("withdraw", ApplicationStatus.Withdrawn, 2)]
    [InlineData("expire", ApplicationStatus.OfferExpired, 4)]
    public async Task NotificationDelivery_RealBusinessEventsReachOnlyTheirPersistedRecipients(
        string flow, ApplicationStatus expectedStatus, int expectedNotifications)
    {
        // Tests in this fixture run sequentially. Only its generated disposable DB is touched.
        await using (var cleanup = database.Context())
        {
            await cleanup.NotificationOutboxes.ExecuteDeleteAsync();
            await cleanup.Notifications.ExecuteDeleteAsync();
        }
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        var stranger = await database.SeedAsync();
        await using (var business = database.Context())
        {
            if (flow != "withdraw") await SendOffer(business, scenario).HandleAsync(new(scenario.JobId, id));
            switch (flow)
            {
                case "confirm": await Respond(business, scenario).ConfirmAsync(id, await OfferPreviewAsync(business, scenario, id)); break;
                case "decline": await Respond(business, scenario).DeclineAsync(id); break;
                case "withdraw": await Withdraw(business, scenario).HandleAsync(new(id)); break;
                case "expire": await ExpireOffer(business, clock: new OfferClock(ApplicationMySqlTestDatabase.Now.AddHours(12)))
                    .HandleAsync(new(id, scenario.Owner)); break;
            }
        }
        await using var before = database.Context();
        var recruiter = await RecruiterIdAsync(scenario);
        var offered = ("APPLICATION_OFFERED", scenario.Owner);
        (string, string)[] subsequent = flow switch
        {
            "offer" => [offered],
            "confirm" => [offered, ("OFFER_CONFIRMED", recruiter)],
            "decline" => [offered, ("OFFER_DECLINED", recruiter)],
            "withdraw" => [("APPLICATION_WITHDRAWN", recruiter)],
            "expire" => [offered, ("APPLICATION_OFFER_EXPIRED", scenario.Owner), ("APPLICATION_OFFER_EXPIRED", recruiter)],
            _ => throw new ArgumentOutOfRangeException(nameof(flow))
        };
        var persisted = await ApplicationNotificationAssertions.PendingAsync(before, id, recruiter, subsequent);
        Assert.Equal(expectedNotifications, persisted.Length);
        var historyCount = await before.ApplicationStatusHistories.CountAsync(r => r.ApplicationId == id);
        var capacity = (await before.JobTimeSlots.FindAsync(scenario.FirstShift))!.Vacancies;
        var sender = new NotificationDeliveryRecorder();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => database.Context());
        services.AddScoped<INotificationOutboxRepository, NotificationOutboxRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<ClaimNotificationOutboxHandler>();
        services.AddScoped<CompleteNotificationOutboxHandler>();
        services.AddScoped<RecordNotificationChannelDeliveryHandler>();
        services.AddScoped<GetNotificationDispatchCandidatesHandler>();
        services.AddSingleton<IClock>(new OfferClock(ApplicationMySqlTestDatabase.Now.AddDays(30)));
        services.AddSingleton<IRealtimeNotifier>(sender);
        await using var provider = services.BuildServiceProvider();
        using var worker = new NotificationOutboxWorker(provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<NotificationOutboxWorker>.Instance, Options.Create(new NotificationOutboxOptions { EnableEmailDelivery=false }));
        Assert.Equal(expectedNotifications, await worker.RunOnceAsync());
        Assert.Equal(0, await worker.RunOnceAsync());
        Assert.Equal(expectedNotifications, sender.Events.Count);
        foreach (var row in persisted)
        {
            var sent = Assert.Single(sender.Events, e => e.Event.Id == row.NotificationId);
            Assert.Equal(row.RecipientUserId, sent.Recipient);
            Assert.Equal($"notification:{row.NotificationId}", sent.Event.EventId);
            Assert.Equal(id, ((System.Text.Json.JsonElement)sent.Event.Payload!).GetProperty("applicationId").GetInt64());
            Assert.NotEqual(stranger.Owner, sent.Recipient);
        }
        await using var check = database.Context();
        Assert.Equal(expectedStatus, (await check.Applications.FindAsync(id))!.Status);
        Assert.Equal(historyCount, await check.ApplicationStatusHistories.CountAsync(r => r.ApplicationId == id));
        Assert.Equal(capacity, (await check.JobTimeSlots.FindAsync(scenario.FirstShift))!.Vacancies);
        Assert.Equal(expectedNotifications, await check.Notifications.CountAsync(r => r.SourceApplicationId == id));
        Assert.All(await check.NotificationOutboxes.Where(r => r.ApplicationId == id).ToArrayAsync(),
            r => Assert.Equal(NotificationOutboxDeliveryStatus.Sent, r.DeliveryStatus));
        var repository = new NotificationRepository(check);
        var hiddenInbox = await new GetNotificationsHandler(repository, new Actor(stranger.Owner)).HandleAsync(new());
        Assert.Empty(hiddenInbox.Value.Items);
        var strangerRead = new MarkNotificationAsReadHandler(repository, new Actor(stranger.Owner));
        Assert.Same(ErrorCode.NotificationNotFound,
            (await Assert.ThrowsAsync<AppException>(() => strangerRead.HandleAsync(new(persisted[0].NotificationId!.Value)))).ErrorCode);
        // Offline recipients still recover the durable inbox and unread badge through the same API handlers.
        foreach (var recipient in persisted.Select(r => r.RecipientUserId).Distinct())
        {
            var actor = new Actor(recipient);
            var inbox = (await new GetNotificationsHandler(repository, actor).HandleAsync(new())).Value;
            var count = new GetUnreadNotificationCountHandler(repository, actor);
            Assert.Equal(persisted.Count(r => r.RecipientUserId == recipient), inbox.TotalCount);
            Assert.Equal(inbox.TotalCount, (await count.HandleAsync(new())).Value.UnreadCount);
            Assert.All(inbox.Items, n => Assert.False(n.IsRead));
            await new MarkNotificationAsReadHandler(repository, actor).HandleAsync(new(inbox.Items.First().Id));
            Assert.Equal(inbox.TotalCount - 1, (await count.HandleAsync(new())).Value.UnreadCount);
        }
    }

    private sealed class NotificationDeliveryRecorder : IRealtimeNotifier
    {
        public List<(string Recipient, RealtimeNotificationEvent Event)> Events { get; } = [];
        public Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default)
        {
            Events.Add((userId, notification));
            return Task.CompletedTask;
        }
    }
}

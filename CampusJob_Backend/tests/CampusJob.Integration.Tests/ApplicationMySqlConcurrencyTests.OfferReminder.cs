using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Offers.Commands.SendOfferReminder;
using CampusJob.Application.Features.Offers.Queries.GetOfferReminderCandidates;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    // Lời mời mẫu gửi lúc Now, hạn sau 12 giờ.
    private static readonly DateTime ReminderDue = ApplicationMySqlTestDatabase.Now.AddHours(12).AddMinutes(-15);

    [ApplicationMySqlFact]
    public async Task OfferReminder_ConcurrentWorkersWriteOneNoticeAndTheNextScanSkipsIt()
    {
        var (a, id) = await SeedResponseAsync();
        await using (var scanContext = database.Context())
        {
            var due = (await ReminderScan(scanContext).HandleAsync(new())).Value.Due;
            Assert.Contains(due, row => row.ApplicationId == id && row.JobSeekerId == a.Owner);
        }

        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        using var timeout = Timeout();
        var first = Remind(firstContext, gate).HandleAsync(new(id, a.Owner), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = Remind(secondContext).HandleAsync(new(id, a.Owner), timeout.Token);
        try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }

        Assert.True((await first).Value);
        Assert.False((await second).Value);
        await using var check = database.Context();
        Assert.Equal(1, await check.NotificationOutboxes.CountAsync(row => row.ApplicationId == id && row.EventType == "OFFER_REMINDER"));
        Assert.Equal(1, await check.Notifications.CountAsync(row => row.UserId == a.Owner && row.NotificationType == "JOB_OFFER_REMINDER"));
        Assert.Equal(ApplicationStatus.Offered, (await check.Applications.FindAsync(id))!.Status);
        Assert.DoesNotContain((await ReminderScan(check).HandleAsync(new())).Value.Due, row => row.ApplicationId == id);
    }

    [ApplicationMySqlFact]
    public async Task OfferReminder_WaitsForAConfirmInProgressAndThenSendsNothing()
    {
        var (a, id) = await SeedResponseAsync();
        await using var apiContext = database.Context();
        await using var workerContext = database.Context();
        var version = await OfferPreviewAsync(apiContext, a, id);
        var gate = new GateUnitOfWork(new EfUnitOfWork(apiContext)) { Pause = true };
        using var timeout = Timeout();
        var response = Respond(apiContext, a, gate, new OfferClock(ReminderDue)).ConfirmAsync(id, version, timeout.Token);
        await WaitFlushedAsync(response, gate, timeout.Token);
        var worker = Remind(workerContext).HandleAsync(new(id, a.Owner), timeout.Token);
        try { await database.WaitForRowLockAsync(workerContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await ObserveAsync(response, worker); }

        Assert.True((await response).IsSuccess);
        Assert.False((await worker).Value);
        await using var check = database.Context();
        Assert.False(await check.NotificationOutboxes.AnyAsync(row => row.ApplicationId == id && row.EventType == "OFFER_REMINDER"));
    }

    private static SendOfferReminderHandler Remind(CampusJobDbContext context, IUnitOfWork? unitOfWork = null) =>
        new(new ApplicationRepository(context), new ShiftPairRepository(context), unitOfWork ?? new EfUnitOfWork(context), new OfferClock(ReminderDue),
            NullLogger<SendOfferReminderHandler>.Instance);

    private static GetOfferReminderCandidatesHandler ReminderScan(CampusJobDbContext context) =>
        new(new ApplicationRepository(context), new OfferClock(ReminderDue));
}

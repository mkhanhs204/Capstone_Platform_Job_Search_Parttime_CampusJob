using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Offers.Queries.GetOfferReminderCandidates;
using CampusJob.Application.Features.ShiftPairs;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task ShiftPair_IsStoredScannedAndReportedOnceOnMySql()
    {
        var a = await database.SeedAsync();
        long first, second;
        await using (var seed = database.Context())
            first = (await Apply(seed, a).HandleAsync(new(a.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true))).Value;
        await using (var seed = database.Context())
            second = (await Apply(seed, a).HandleAsync(new(a.AdjacentShift, AttachCurrentCv: true, AiScreeningConsent: true))).Value;
        await using (var seed = database.Context())
            await MakeOfferAsync(seed, second);

        long pairId;
        await using (var context = database.Context())
            pairId = (await CreatePair(context, a.Owner).HandleAsync(new(first, second))).Value.PairId;

        await using (var context = database.Context())
        {
            // Truy vấn quét nhắc hạn phải dịch được sang MySQL cùng dữ liệu cặp.
            var rows = await new ApplicationRepository(context).GetOfferReminderScanRowsAsync(
                ApplicationMySqlTestDatabase.Now, ApplicationMySqlTestDatabase.Now.AddHours(12), 50, 0);
            var pair = Assert.Single(rows.Single(row => row.ApplicationId == second).Pairs!);
            Assert.Equal((false, ApplicationStatus.Pending), (pair.IsPrimary, pair.PrimaryStatus));
            Assert.Contains(await new ShiftPairRepository(context).GetOpenPairsAsync(100, 0), row => row.PairId == pairId);
        }

        await using (var context = database.Context())
        {
            var item = (await context.Applications.FindAsync(first))!;
            item.MoveToTestStatus(ApplicationStatus.Rejected);
            await context.SaveChangesAsync();
        }

        ShiftPairScanRow scanned;
        await using (var context = database.Context())
            scanned = Assert.Single(await new ShiftPairRepository(context).GetPendingOutcomesAsync(100, 0), row => row.PairId == pairId);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var context = database.Context();
            await new NotifyPairOutcomeHandler(new ApplicationRepository(context), new ShiftPairRepository(context),
                new EfUnitOfWork(context), new OfferClock(ApplicationMySqlTestDatabase.Now),
                NullLogger<NotifyPairOutcomeHandler>.Instance).HandleAsync(scanned);
        }

        await using var check = database.Context();
        Assert.Equal(1, await check.NotificationOutboxes.CountAsync(row => row.EventKey == $"PAIR_PRIMARY_ENDED:{pairId}"));
        Assert.NotNull((await check.ShiftPairs.SingleAsync(row => row.Id == pairId)).PrimaryOutcomeNotifiedAtUtc);
        Assert.Equal(ApplicationStatus.Offered, (await check.Applications.FindAsync(second))!.Status);
        Assert.DoesNotContain(await new ShiftPairRepository(check).GetPendingOutcomesAsync(100, 0), row => row.PairId == pairId);
    }

    private static CreateShiftPairHandler CreatePair(CampusJobDbContext context, string owner) =>
        new(new ApplicationRepository(context), new ShiftPairRepository(context), new Actor(owner), new UserRepository(context),
            new EfUnitOfWork(context), new OfferClock(ApplicationMySqlTestDatabase.Now), NullLogger<CreateShiftPairHandler>.Instance);
}

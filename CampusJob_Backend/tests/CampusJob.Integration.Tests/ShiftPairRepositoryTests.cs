using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public sealed class ShiftPairRepositoryTests
{
    [Fact]
    public async Task ScansReturnOnlyPairsThatStillNeedWork()
    {
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        context.Applications.AddRange(
            Item(1, ApplicationStatus.Pending), Item(2, ApplicationStatus.Offered),
            Item(3, ApplicationStatus.Rejected), Item(4, ApplicationStatus.Completed));
        context.ShiftPairs.AddRange(
            Pair(1, 1, 2),                                   // cả hai còn mở
            Pair(2, 3, 1),                                   // ca 1 không thành, chưa báo
            Pair(3, 1, 3, secondaryNotified: true),          // ca 2 không thành, đã báo
            Pair(4, 4, 2));                                  // ca 1 đã làm xong: không báo, không còn mở
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new ShiftPairRepository(context);

        Assert.Equal([2L], (await repository.GetPendingOutcomesAsync(10, 0)).Select(x => x.PairId));
        Assert.Equal([1L], (await repository.GetOpenPairsAsync(10, 0)).Select(x => x.PairId));
        Assert.Empty(await repository.GetOpenPairsAsync(10, 1));
        Assert.Equal([1L, 4L], (await repository.GetByApplicationAsync(2, "owner")).Select(x => x.Id));
        Assert.Null(await repository.GetOwnedAsync(1, "someone-else"));
    }

    [Fact]
    public void PairWorkerIsRegisteredOnce()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MyCnn"] = "Server=localhost;Database=unused;"
        }).Build());

        Assert.Single(services, row => row.ServiceType == typeof(IHostedService) && row.ImplementationType == typeof(PairOutcomeWorker));
    }

    private static ShiftPair Pair(long id, long primary, long secondary, bool secondaryNotified = false) => new()
    {
        Id = id, JobSeekerId = "owner", PrimaryApplicationId = primary, SecondaryApplicationId = secondary,
        SecondaryOutcomeNotifiedAtUtc = secondaryNotified ? DateTime.UtcNow : null
    };

    private static JobApplication Item(long id, ApplicationStatus status)
    {
        var item = new JobApplication { Id = id, JobId = 10, JobSeekerId = "owner", JobTimeSlotId = id };
        item.MoveToTestStatus(status);
        return item;
    }
}

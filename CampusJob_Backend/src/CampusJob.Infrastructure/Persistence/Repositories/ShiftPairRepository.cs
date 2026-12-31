using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class ShiftPairRepository(CampusJobDbContext dbContext) : IShiftPairRepository
{
    public Task<ShiftPair?> GetBySecondaryAsync(long secondaryApplicationId, CancellationToken cancellationToken = default) =>
        dbContext.ShiftPairs.AsTracking()
            .SingleOrDefaultAsync(pair => pair.SecondaryApplicationId == secondaryApplicationId, cancellationToken);

    public Task<ShiftPair?> GetOwnedAsync(long pairId, string jobSeekerId, CancellationToken cancellationToken = default) =>
        dbContext.ShiftPairs.AsTracking()
            .SingleOrDefaultAsync(pair => pair.Id == pairId && pair.JobSeekerId == jobSeekerId, cancellationToken);

    public async Task<IReadOnlyList<ShiftPair>> GetByApplicationAsync(long applicationId, string jobSeekerId,
        CancellationToken cancellationToken = default) =>
        await dbContext.ShiftPairs.AsTracking()
            .Where(pair => pair.JobSeekerId == jobSeekerId &&
                (pair.PrimaryApplicationId == applicationId || pair.SecondaryApplicationId == applicationId))
            .OrderBy(pair => pair.Id)
            .ToListAsync(cancellationToken);

    public Task AddAsync(ShiftPair pair, CancellationToken cancellationToken = default)
    {
        dbContext.ShiftPairs.Add(pair);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(ShiftPair pair, CancellationToken cancellationToken = default)
    {
        dbContext.ShiftPairs.Remove(pair);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<ShiftPairScanRow>> GetPendingOutcomesAsync(int batchSize, long afterPairId,
        CancellationToken cancellationToken = default) =>
        await dbContext.ShiftPairs.AsNoTracking()
            .Where(pair => pair.Id > afterPairId &&
                (pair.PrimaryOutcomeNotifiedAtUtc == null &&
                    (pair.PrimaryApplication.Status == ApplicationStatus.Rejected ||
                     pair.PrimaryApplication.Status == ApplicationStatus.OfferExpired ||
                     pair.PrimaryApplication.Status == ApplicationStatus.Withdrawn ||
                     pair.PrimaryApplication.Status == ApplicationStatus.Declined ||
                     pair.PrimaryApplication.Status == ApplicationStatus.CancelledConflict) ||
                 pair.SecondaryOutcomeNotifiedAtUtc == null &&
                    (pair.SecondaryApplication.Status == ApplicationStatus.Rejected ||
                     pair.SecondaryApplication.Status == ApplicationStatus.OfferExpired ||
                     pair.SecondaryApplication.Status == ApplicationStatus.Withdrawn ||
                     pair.SecondaryApplication.Status == ApplicationStatus.Declined ||
                     pair.SecondaryApplication.Status == ApplicationStatus.CancelledConflict)))
            .OrderBy(pair => pair.Id).Take(batchSize)
            .Select(pair => new ShiftPairScanRow(pair.Id, pair.JobSeekerId, pair.SecondaryApplicationId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ShiftPairScanRow>> GetOpenPairsAsync(int batchSize, long afterPairId,
        CancellationToken cancellationToken = default) =>
        await dbContext.ShiftPairs.AsNoTracking()
            .Where(pair => pair.Id > afterPairId &&
                (pair.PrimaryApplication.Status == ApplicationStatus.Pending ||
                 pair.PrimaryApplication.Status == ApplicationStatus.Offered ||
                 pair.PrimaryApplication.Status == ApplicationStatus.Confirmed) &&
                (pair.SecondaryApplication.Status == ApplicationStatus.Pending ||
                 pair.SecondaryApplication.Status == ApplicationStatus.Offered ||
                 pair.SecondaryApplication.Status == ApplicationStatus.Confirmed))
            .OrderBy(pair => pair.Id).Take(batchSize)
            .Select(pair => new ShiftPairScanRow(pair.Id, pair.JobSeekerId, pair.SecondaryApplicationId))
            .ToListAsync(cancellationToken);
}

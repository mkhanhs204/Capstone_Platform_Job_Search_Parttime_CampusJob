using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Analytics.Commands.RebuildDailyAnalytics;

public sealed class RebuildDailyAnalyticsHandler(IAnalyticsRepository repository, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task HandleAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        if (date == DateOnly.MinValue || date >= VietnamAnalyticsCalendar.GetDate(clock.UtcNow))
            throw new AppException(ErrorCode.AnalyticsDateRangeInvalid);

        var counts = await repository.CalculateAsync(VietnamAnalyticsCalendar.StartUtc(date),
            VietnamAnalyticsCalendar.StartUtc(date.AddDays(1)), cancellationToken);
        await repository.UpsertSnapshotAsync(new DailyAnalyticsSnapshot
        {
            StatsDate = date, JobsCreated = counts.JobsCreated, ReportsCreated = counts.ReportsCreated,
            CalculatedAtUtc = clock.UtcNow
        }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> RefreshHistoricalAsync(CancellationToken cancellationToken = default)
    {
        var today = VietnamAnalyticsCalendar.GetDate(clock.UtcNow);
        var yesterday = today.AddDays(-1);
        var first = await repository.GetFirstSourceDateAsync(cancellationToken) ?? yesterday;
        if (first > yesterday) first = yesterday;
        var snapshots = await repository.GetSnapshotsAsync(first, today, cancellationToken);
        var existing = snapshots.Select(snapshot => snapshot.StatsDate).ToHashSet();
        var processed = 0;
        // Backfill gaps after downtime, including days with no activity; refresh yesterday on every run.
        for (var date = first; date < today; date = date.AddDays(1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (date == yesterday || !existing.Contains(date))
            {
                await HandleAsync(date, cancellationToken);
                processed++;
            }
        }
        return processed;
    }
}

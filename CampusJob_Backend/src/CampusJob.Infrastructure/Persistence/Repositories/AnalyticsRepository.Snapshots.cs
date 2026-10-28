using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Analytics;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed partial class AnalyticsRepository
{
    public async Task<AnalyticsCounts> CalculateAsync(DateTime fromUtc, DateTime toUtcExclusive,
        CancellationToken cancellationToken = default)
    {
        var jobs = await context.Jobs.AsNoTracking().LongCountAsync(
            job => job.CreatedAtUtc >= fromUtc && job.CreatedAtUtc < toUtcExclusive, cancellationToken);
        var reports = await context.Reports.AsNoTracking().LongCountAsync(
            report => report.CreatedAtUtc >= fromUtc && report.CreatedAtUtc < toUtcExclusive, cancellationToken);
        return new(jobs, reports);
    }

    public async Task<IReadOnlyList<DailyAnalyticsSnapshot>> GetSnapshotsAsync(DateOnly fromDate,
        DateOnly toDateExclusive, CancellationToken cancellationToken = default) =>
        await context.DailyAnalyticsSnapshots.AsNoTracking()
            .Where(snapshot => snapshot.StatsDate >= fromDate && snapshot.StatsDate < toDateExclusive)
            .OrderBy(snapshot => snapshot.StatsDate).ToListAsync(cancellationToken);

    public async Task UpsertSnapshotAsync(DailyAnalyticsSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        var existing = await context.DailyAnalyticsSnapshots.FindAsync([snapshot.StatsDate], cancellationToken);
        if (existing is null)
            await context.DailyAnalyticsSnapshots.AddAsync(snapshot, cancellationToken);
        else
        {
            existing.JobsCreated = snapshot.JobsCreated;
            existing.ReportsCreated = snapshot.ReportsCreated;
            existing.CalculatedAtUtc = snapshot.CalculatedAtUtc;
        }
    }

    public async Task<DateOnly?> GetFirstSourceDateAsync(CancellationToken cancellationToken = default)
    {
        var job = await context.Jobs.MinAsync(row => (DateTime?)row.CreatedAtUtc, cancellationToken);
        var report = await context.Reports.MinAsync(row => (DateTime?)row.CreatedAtUtc, cancellationToken);
        var first = job is null ? report : report is null || job < report ? job : report;
        return first.HasValue ? VietnamAnalyticsCalendar.GetDate(first.Value) : null;
    }
}

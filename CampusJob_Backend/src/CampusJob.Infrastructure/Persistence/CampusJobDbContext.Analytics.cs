using CampusJob.Application.Features.Analytics;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence;

public partial class CampusJobDbContext
{
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var audits = CaptureAudits();
        var dates = GetChangedAnalyticsDates();
        if (dates.Count > 0)
            DailyAnalyticsSnapshots.RemoveRange(DailyAnalyticsSnapshots.Where(row => dates.Contains(row.StatsDate)).ToList());
        var result = base.SaveChanges(acceptAllChangesOnSuccess);
        PublishAuditsAsync(audits).GetAwaiter().GetResult();
        return result;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var audits = CaptureAudits();
        var dates = GetChangedAnalyticsDates();
        if (dates.Count > 0)
        {
            var stale = await DailyAnalyticsSnapshots.Where(row => dates.Contains(row.StatsDate)).ToListAsync(cancellationToken);
            DailyAnalyticsSnapshots.RemoveRange(stale);
        }
        // Snapshot invalidation and source mutations are persisted in the same SaveChanges transaction.
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        await PublishAuditsAsync(audits).ConfigureAwait(false);
        return result;
    }

    private HashSet<DateOnly> GetChangedAnalyticsDates()
    {
        var dates = new HashSet<DateOnly>();
        foreach (var entry in ChangeTracker.Entries().Where(entry => entry.Entity is Job or Report))
        {
            var created = entry.Property(nameof(Job.CreatedAtUtc));
            if (entry.State == EntityState.Modified &&
                (!created.IsModified || Equals(created.OriginalValue, created.CurrentValue))) continue;
            if (entry.State is EntityState.Deleted or EntityState.Modified)
                dates.Add(VietnamAnalyticsCalendar.GetDate((DateTime)created.OriginalValue!));
            if (entry.State is EntityState.Added or EntityState.Modified)
                dates.Add(VietnamAnalyticsCalendar.GetDate((DateTime)created.CurrentValue!));
        }
        return dates;
    }
}

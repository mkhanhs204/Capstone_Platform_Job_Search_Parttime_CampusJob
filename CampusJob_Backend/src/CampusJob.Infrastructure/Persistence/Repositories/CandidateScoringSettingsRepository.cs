using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class CandidateScoringSettingsRepository(CampusJobDbContext db) : ICandidateScoringSettingsRepository
{
    public async Task<CandidateScoringSettings> GetAsync(CancellationToken cancellationToken = default) =>
        await db.CandidateScoringSettings.AsNoTracking().SingleOrDefaultAsync(
            settings => settings.Id == CandidateScoringSettings.SingletonId, cancellationToken)
        ?? CandidateScoringSettings.Default;

    public async Task SaveAsync(
        CandidateScoringSettings settings,
        CancellationToken cancellationToken = default,
        bool preserveGeneralCriterionPassThreshold = false)
    {
        var current = await db.CandidateScoringSettings.FindAsync([CandidateScoringSettings.SingletonId], cancellationToken);
        if (current is null)
        {
            db.CandidateScoringSettings.Add(settings);
        }
        else
        {
            var entry = db.Entry(current);
            entry.CurrentValues.SetValues(preserveGeneralCriterionPassThreshold
                ? settings with { GeneralCriterionPassThreshold = current.GeneralCriterionPassThreshold }
                : settings);
            entry.State = EntityState.Modified;
            if (preserveGeneralCriterionPassThreshold)
                entry.Property(e => e.GeneralCriterionPassThreshold).IsModified = false;
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

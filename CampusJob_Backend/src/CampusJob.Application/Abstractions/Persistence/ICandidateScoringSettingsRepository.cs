using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface ICandidateScoringSettingsRepository
{
    Task<CandidateScoringSettings> GetAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(
        CandidateScoringSettings settings,
        CancellationToken cancellationToken = default,
        bool preserveGeneralCriterionPassThreshold = false);
}

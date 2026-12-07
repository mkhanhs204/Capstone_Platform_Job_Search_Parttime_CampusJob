using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Tests;

internal sealed class CandidateScoringSettingsRepositoryStub : ICandidateScoringSettingsRepository
{
    public CandidateScoringSettings Settings { get; set; } = CandidateScoringSettings.Default;

    public Task<CandidateScoringSettings> GetAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Settings);

    public Task SaveAsync(
        CandidateScoringSettings settings,
        CancellationToken cancellationToken = default,
        bool preserveGeneralCriterionPassThreshold = false)
    {
        Settings = preserveGeneralCriterionPassThreshold
            ? settings with { GeneralCriterionPassThreshold = Settings.GeneralCriterionPassThreshold }
            : settings;
        return Task.CompletedTask;
    }
}

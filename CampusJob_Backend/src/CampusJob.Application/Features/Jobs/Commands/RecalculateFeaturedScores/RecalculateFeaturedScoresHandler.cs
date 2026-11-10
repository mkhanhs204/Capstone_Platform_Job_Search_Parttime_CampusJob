using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;

public class RecalculateFeaturedScoresHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly FeaturedJobScoringOptions _options;

    public RecalculateFeaturedScoresHandler(
        IJobRepository jobRepository,
        FeaturedJobScoringOptions? options = null)
    {
        _jobRepository = jobRepository;
        _options = options ?? new FeaturedJobScoringOptions();
    }

    public async Task<Result<int>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var weights = _options.ToWeights();
        var batchSize = Math.Clamp(_options.BatchSize, 50, 2000);
        long afterId = 0;
        var updated = 0;

        while (true)
        {
            var batch = await _jobRepository.GetFeaturedScoreInputsAsync(nowUtc, afterId, batchSize, cancellationToken);
            if (batch.Count == 0)
            {
                break;
            }

            var scores = batch.ToDictionary(
                x => x.JobId,
                x => FeaturedJobScoring.Compute(x.ToScoringInput(), nowUtc, weights));

            await _jobRepository.UpdateFeaturedScoresAsync(scores, nowUtc, cancellationToken);
            updated += batch.Count;
            afterId = batch[^1].JobId;

            if (batch.Count < batchSize)
            {
                break;
            }
        }

        await _jobRepository.ResetIneligibleFeaturedScoresAsync(nowUtc, cancellationToken);
        return Result<int>.Success(updated);
    }
}

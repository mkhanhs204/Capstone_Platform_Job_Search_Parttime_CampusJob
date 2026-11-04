using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;

namespace CampusJob.Application.Features.Jobs.Queries.GetAutoCompletionCandidates;

public sealed record GetAutoCompletionCandidatesQuery(int BatchSize = 50, long AfterApplicationId = 0);
public sealed record AutoCompletionCandidateDto(long ApplicationId, string JobSeekerId);

public class GetAutoCompletionCandidatesHandler(IApplicationRepository applicationRepository, IClock clock)
{
    public async Task<Result<IReadOnlyList<AutoCompletionCandidateDto>>> HandleAsync(
        GetAutoCompletionCandidatesQuery query, CancellationToken cancellationToken = default)
    {
        if (query.BatchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(query.BatchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(query.AfterApplicationId);
        cancellationToken.ThrowIfCancellationRequested();
        var nowUtc = clock.UtcNow;
        if (nowUtc < DateTime.MinValue.Add(ApplicationAutoCompletionPolicy.GracePeriod))
            return Result<IReadOnlyList<AutoCompletionCandidateDto>>.Success([]);

        var applications = await applicationRepository.GetConfirmedApplicationsOverdueForCompletionAsync(
            nowUtc.Subtract(ApplicationAutoCompletionPolicy.GracePeriod), query.BatchSize, cancellationToken,
            query.AfterApplicationId);
        return Result<IReadOnlyList<AutoCompletionCandidateDto>>.Success(applications
            .Select(application => new AutoCompletionCandidateDto(application.Id, application.JobSeekerId)).ToArray());
    }
}

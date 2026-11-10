using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Notifications.Queries.GetNotificationDispatchCandidates;

public sealed record GetNotificationDispatchCandidatesQuery(int BatchSize = 50, long AfterId = 0);

public sealed class GetNotificationDispatchCandidatesHandler(INotificationOutboxRepository repository, IClock clock)
{
    public async Task<Result<IReadOnlyList<long>>> HandleAsync(GetNotificationDispatchCandidatesQuery query, CancellationToken cancellationToken = default)
    {
        if (query.BatchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(query.BatchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(query.AfterId);
        return Result<IReadOnlyList<long>>.Success(await repository.GetDispatchCandidateIdsAsync(
            clock.UtcNow, query.BatchSize, query.AfterId, cancellationToken));
    }
}

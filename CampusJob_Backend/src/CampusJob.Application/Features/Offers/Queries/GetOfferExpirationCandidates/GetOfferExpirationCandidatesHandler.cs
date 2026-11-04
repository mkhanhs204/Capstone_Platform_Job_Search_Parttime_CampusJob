using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Offers.DTOs;

namespace CampusJob.Application.Features.Offers.Queries.GetOfferExpirationCandidates;

public sealed record GetOfferExpirationCandidatesQuery(int BatchSize = 50, long AfterApplicationId = 0);

public class GetOfferExpirationCandidatesHandler(IApplicationRepository applications, IClock clock)
{
    public async Task<Result<IReadOnlyList<OfferExpirationCandidateDto>>> HandleAsync(GetOfferExpirationCandidatesQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.BatchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(query.BatchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(query.AfterApplicationId);
        cancellationToken.ThrowIfCancellationRequested();
        var rows = await applications.GetOfferExpirationCandidatesAsync(clock.UtcNow, query.BatchSize,
            query.AfterApplicationId, cancellationToken);
        return Result<IReadOnlyList<OfferExpirationCandidateDto>>.Success(rows);
    }
}

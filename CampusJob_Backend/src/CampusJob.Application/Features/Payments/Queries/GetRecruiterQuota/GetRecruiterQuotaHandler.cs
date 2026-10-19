using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;

public class GetRecruiterQuotaHandler
{
    private readonly IRecruiterRepository _recruiterRepository;

    public GetRecruiterQuotaHandler(IRecruiterRepository recruiterRepository)
    {
        _recruiterRepository = recruiterRepository;
    }

    public async Task<Result<RecruiterQuotaDto>> HandleAsync(
        GetRecruiterQuotaQuery query,
        CancellationToken cancellationToken = default)
    {
        var exists = await _recruiterRepository.ExistsAsync(query.RecruiterId, cancellationToken);
        if (!exists)
            return Result<RecruiterQuotaDto>.Failure($"Recruiter '{query.RecruiterId}' was not found.");

        var quota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(query.RecruiterId, cancellationToken);

        var dto = new RecruiterQuotaDto(
            query.RecruiterId,
            quota?.NormalPostsRemaining ?? 0,
            quota?.UrgentPostsRemaining ?? 0
        );

        return Result<RecruiterQuotaDto>.Success(dto);
    }
}

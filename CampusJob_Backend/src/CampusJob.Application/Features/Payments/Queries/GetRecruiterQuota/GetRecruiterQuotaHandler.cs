using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Payments.DTOs;

namespace CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;

public class GetRecruiterQuotaHandler
{
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly ICurrentUser _currentUser;

    public GetRecruiterQuotaHandler(
        IRecruiterRepository recruiterRepository,
        ICurrentUser currentUser)
    {
        _recruiterRepository = recruiterRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<RecruiterQuotaDto>> HandleAsync(
        GetRecruiterQuotaQuery query,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        var exists = await _recruiterRepository.ExistsAsync(currentUserId, cancellationToken);
        if (!exists)
        {
            throw new AppException(ErrorCode.RecruiterNotFound);
        }

        var quota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(currentUserId, cancellationToken);

        var dto = new RecruiterQuotaDto(
            currentUserId,
            quota?.NormalPostsRemaining ?? 0,
            quota?.UrgentPostsRemaining ?? 0
        );

        return Result<RecruiterQuotaDto>.Success(dto);
    }
}

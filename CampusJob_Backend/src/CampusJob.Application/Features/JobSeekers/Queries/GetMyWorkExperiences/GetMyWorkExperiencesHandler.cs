using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperiences;

public sealed class GetMyWorkExperiencesHandler(ICurrentUser currentUser, IJobSeekerRepository profiles,
    IJobSeekerWorkExperienceRepository experiences)
{
    public async Task<Result<PaginatedResult<WorkExperienceDto>>> HandleAsync(GetMyWorkExperiencesQuery query,
        CancellationToken cancellationToken = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.AuthenticationRequired);
        if (query.PageNumber < 1 || query.PageSize is < 1 or > 100 || (long)(query.PageNumber - 1) * query.PageSize > int.MaxValue)
            throw new AppException(ErrorCode.WorkExperiencePaginationInvalid);
        if (!await profiles.ExistsAsync(owner, cancellationToken)) throw new AppException(ErrorCode.JobSeekerNotFound);
        var (items, count) = await experiences.ListOwnedAsync(owner, query.PageNumber, query.PageSize, cancellationToken);
        return Result<PaginatedResult<WorkExperienceDto>>.Success(new(
            items.Select(WorkExperienceDto.From).ToList(), count, query.PageNumber, query.PageSize));
    }
}

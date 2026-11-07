using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Applications.Queries.GetMyApplications;

public class GetMyApplicationsHandler
{
    private readonly IApplicationRepository _applicationRepository;
    private readonly ICurrentUser _currentUser;

    public GetMyApplicationsHandler(IApplicationRepository applicationRepository, ICurrentUser currentUser)
    {
        _applicationRepository = applicationRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<ApplicationDto>>> HandleAsync(GetMyApplicationsQuery query, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // Bound Skip to Int32 as well as limiting the page size.
        if (query.PageNumber < 1 || query.PageSize is < 1 or > 50 ||
            (long)(query.PageNumber - 1) * query.PageSize > int.MaxValue)
            throw new AppException(ErrorCode.ApplicationHistoryPaginationInvalid);

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            throw new AppException(ErrorCode.ApplicationHistoryStatusInvalid);

        var (applications, totalCount) = await _applicationRepository.GetMyApplicationsPagedAsync(
            userId, query.Status, query.PageNumber, query.PageSize, cancellationToken);

        var dtos = applications.Select(a => new ApplicationDto(
            a.Id,
            a.JobSeekerId,
            a.JobId != 0 ? a.JobId : (a.JobTimeSlot?.JobId ?? 0),
            a.JobTimeSlotId,
            a.JobTimeSlot?.Job?.Title ?? string.Empty,
            a.JobTimeSlot?.Job?.Recruiter?.CompanyName ?? string.Empty,
            a.JobTimeSlot?.WorkDate ?? DateOnly.MinValue,
            a.JobTimeSlot?.StartTime ?? TimeSpan.Zero,
            a.JobTimeSlot?.EndTime ?? TimeSpan.Zero,
            a.JobTimeSlot?.Job?.Salary,
            a.Status,
            a.AppliedAtUtc,
            a.OfferExpiresAtUtc
        )).ToList();

        return Result<PaginatedResult<ApplicationDto>>.Success(
            new PaginatedResult<ApplicationDto>(dtos, totalCount, query.PageNumber, query.PageSize));
    }
}

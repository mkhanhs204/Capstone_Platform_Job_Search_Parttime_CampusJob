using CampusJob.Application.Features.Applications;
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

        if (query.JobId is <= 0)
            throw new AppException(ErrorCode.ApplicationTargetInvalid);

        var (applications, totalCount) = await _applicationRepository.GetMyApplicationsPagedAsync(
            userId, query.Status, query.PageNumber, query.PageSize, query.JobId, cancellationToken);

        var dtos = applications.Select(a =>
        {
            var job = a.JobTimeSlot?.Job ?? a.Job;
            var recruiter = job?.Recruiter;
            return new ApplicationDto(
                a.Id,
                a.JobSeekerId,
                a.JobId != 0 ? a.JobId : (a.JobTimeSlot?.JobId ?? 0),
                a.JobTimeSlotId,
                job?.Title ?? string.Empty,
                recruiter?.CompanyName ?? string.Empty,
                a.JobTimeSlot?.WorkDate ?? a.JobRecurringShift?.StartDate ?? DateOnly.MinValue,
                a.JobTimeSlot?.StartTime ?? a.JobRecurringShift?.StartTime ?? TimeSpan.Zero,
                a.JobTimeSlot?.EndTime ?? a.JobRecurringShift?.EndTime ?? TimeSpan.Zero,
                job?.Salary,
                a.Status,
                a.AppliedAtUtc,
                ApplicationWorkMapping.AsUtc(a.OfferExpiresAtUtc),
                recruiter?.LogoUrl ?? recruiter?.User?.AvatarUrl,
                job?.Address ?? recruiter?.CompanyAddress,
                ApplicationContactPolicy.GetRecruiterContact(a.Status, recruiter)
            ).WithWorkDetails(a);
        }).ToList();

        return Result<PaginatedResult<ApplicationDto>>.Success(
            new PaginatedResult<ApplicationDto>(dtos, totalCount, query.PageNumber, query.PageSize));
    }
}

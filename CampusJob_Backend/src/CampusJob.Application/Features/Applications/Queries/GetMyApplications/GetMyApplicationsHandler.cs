using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Applications.Queries.GetMyApplications;

public class GetMyApplicationsHandler
{
    private readonly IApplicationRepository _applicationRepository;

    public GetMyApplicationsHandler(IApplicationRepository applicationRepository)
    {
        _applicationRepository = applicationRepository;
    }

    public async Task<Result<IReadOnlyList<ApplicationDto>>> HandleAsync(GetMyApplicationsQuery query, CancellationToken cancellationToken = default)
    {
        var applications = await _applicationRepository.GetBySeekerIdAsync(query.JobSeekerId, cancellationToken);

        var dtos = applications.Select(a => new ApplicationDto(
            a.Id,
            a.JobSeekerId,
            a.JobTimeSlotId,
            a.JobTimeSlot?.Job?.Title ?? string.Empty,
            a.JobTimeSlot?.WorkDate ?? DateOnly.MinValue,
            a.JobTimeSlot?.TimeRange.StartTime ?? TimeSpan.Zero,
            a.JobTimeSlot?.TimeRange.EndTime ?? TimeSpan.Zero,
            a.JobTimeSlot?.Job?.SalaryPerHour.Amount ?? 0,
            a.Status,
            a.CreatedAtUtc
        )).ToList();

        return Result<IReadOnlyList<ApplicationDto>>.Success(dtos);
    }
}

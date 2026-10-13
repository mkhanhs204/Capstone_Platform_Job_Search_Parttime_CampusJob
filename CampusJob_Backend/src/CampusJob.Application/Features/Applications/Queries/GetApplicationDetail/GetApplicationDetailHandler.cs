using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;

public class GetApplicationDetailHandler
{
    private readonly IApplicationRepository _applicationRepository;

    public GetApplicationDetailHandler(IApplicationRepository applicationRepository)
    {
        _applicationRepository = applicationRepository;
    }

    public async Task<Result<ApplicationDetailDto>> HandleAsync(GetApplicationDetailQuery query, CancellationToken cancellationToken = default)
    {
        var application = await _applicationRepository.GetByIdAsync(query.ApplicationId, cancellationToken);
        if (application == null)
            throw new NotFoundException("Application", query.ApplicationId);

        var dto = new ApplicationDetailDto(
            application.Id,
            application.JobSeekerId,
            application.JobSeeker?.User?.FullName ?? string.Empty,
            application.JobTimeSlotId,
            application.JobTimeSlot?.Job?.Title ?? string.Empty,
            application.JobTimeSlot?.Job?.Description ?? string.Empty,
            application.JobTimeSlot?.Job?.Recruiter?.CompanyName ?? string.Empty,
            application.JobTimeSlot?.WorkDate ?? DateOnly.MinValue,
            application.JobTimeSlot?.TimeRange.StartTime ?? TimeSpan.Zero,
            application.JobTimeSlot?.TimeRange.EndTime ?? TimeSpan.Zero,
            application.JobTimeSlot?.Job?.SalaryPerHour.Amount ?? 0,
            application.CoverNote,
            application.Status,
            application.AiScreeningScore,
            application.AiScreeningFeedback,
            application.CreatedAtUtc,
            application.UpdatedAtUtc
        );

        return Result<ApplicationDetailDto>.Success(dto);
    }
}

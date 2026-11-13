using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Categories.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Categories.Queries.GetCategories;

public record GetCategoriesQuery;

public class GetCategoriesHandler
{
    private readonly IJobRepository _jobRepository;

    public GetCategoriesHandler(IJobRepository jobRepository)
    {
        _jobRepository = jobRepository;
    }

    public async Task<Result<IReadOnlyList<CategoryDto>>> HandleAsync(
        GetCategoriesQuery query, 
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var categories = await _jobRepository.GetAllCategoriesAsync(cancellationToken);
        var dtos = categories.Select(c => new CategoryDto(
            c.Id,
            c.Name,
            c.Description,
            c.Jobs.Count(j => 
                JobPublicationRules.IsPublic(j, now) &&
                (
                    (j.JobType == JobType.SpecificShift && (j.JobTimeSlots == null || j.JobTimeSlots.Count == 0 || j.JobTimeSlots.Any(s =>
                    {
                        var occupied = s.Applications?.Count(a =>
                            a.Status == ApplicationStatus.Confirmed ||
                            (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now)) ?? 0;
                        return s.Vacancies > occupied;
                    }))) ||
                    (j.JobType == JobType.RecurringParttime && (j.RecurringShifts == null || j.RecurringShifts.Count == 0 || j.RecurringShifts.Any(s =>
                    {
                        var occupied = s.Applications?.Count(a =>
                            a.Status == ApplicationStatus.Confirmed ||
                            (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now)) ?? 0;
                        return s.Vacancies > occupied;
                    }))) ||
                    (j.JobType == JobType.ProjectDeadline && (
                        (j.Deadline == null || j.Deadline >= now) &&
                        (j.Vacancies > (j.Applications?.Count(a =>
                            a.Status == ApplicationStatus.Confirmed ||
                            (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now)) ?? 0))
                    ))
                )
            )
        )).ToList();

        return Result<IReadOnlyList<CategoryDto>>.Success(dtos);
    }
}

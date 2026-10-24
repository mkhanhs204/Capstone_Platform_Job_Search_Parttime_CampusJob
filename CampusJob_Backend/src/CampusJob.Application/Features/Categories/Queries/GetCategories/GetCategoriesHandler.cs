using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Categories.DTOs;
using CampusJob.Domain.Enums;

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
        var categories = await _jobRepository.GetAllCategoriesAsync(cancellationToken);
        var dtos = categories.Select(c => new CategoryDto(
            c.Id,
            c.Name,
            c.Description,
            c.Jobs.Count(j => j.Status == JobStatus.Open && !j.IsHidden)
        )).ToList();

        return Result<IReadOnlyList<CategoryDto>>.Success(dtos);
    }
}

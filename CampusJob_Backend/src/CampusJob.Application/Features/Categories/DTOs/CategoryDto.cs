namespace CampusJob.Application.Features.Categories.DTOs;

public record CategoryDto(
    int Id,
    string Name,
    string? Description,
    int TotalActiveJobs
);

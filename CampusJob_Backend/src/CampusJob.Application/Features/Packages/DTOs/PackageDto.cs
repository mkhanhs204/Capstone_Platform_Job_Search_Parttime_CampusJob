namespace CampusJob.Application.Features.Packages.DTOs;

public record PackageDto(
    long Id,
    string Name,
    decimal Price,
    int? NormalPostLimit,
    int? UrgentPostLimit,
    string? Description = null);

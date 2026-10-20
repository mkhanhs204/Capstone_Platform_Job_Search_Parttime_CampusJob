using System.ComponentModel.DataAnnotations;
using CampusJob.Domain.Enums;

namespace CampusJob.API.Contracts.JobSeekers;

public sealed class UploadPortfolioMediaRequest
{
    [Required]
    public PortfolioMediaType? MediaType { get; init; }

    [Required]
    public required IFormFile File { get; init; }

    public string? Caption { get; init; }
}

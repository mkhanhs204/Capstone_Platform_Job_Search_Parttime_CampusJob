using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Reviews.DTOs;

public record MyReviewsSummaryDto
{
    public double? AverageRating { get; init; }
    public int TotalReviewsCount { get; init; }
    public bool IsEligibleForAiScreening { get; init; }
    public int CompletedCountAllTime { get; init; }
    public int NoShowCountLast12Months { get; init; }
    public int VisibleCount { get; init; }
    public int DisputedCount { get; init; }
    public int HiddenCount { get; init; }
}

public record MyReviewItemDto
{
    public long ReviewId { get; init; }
    public long ApplicationId { get; init; }
    public long JobId { get; init; }
    public string JobTitle { get; init; } = string.Empty;
    public JobType JobType { get; init; }
    public bool IsRemote { get; init; }
    public string CompanyName { get; init; } = string.Empty;
    public string? CompanyLogoUrl { get; init; }
    public bool IsCompanyVerified { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public bool IsHidden { get; init; }
    public string DisputeStatus { get; init; } = "NONE";
    public long? DisputeReportId { get; init; }
    public string? DisputeResolutionNote { get; init; }
    public bool CanReport { get; init; }
}

public record MyReviewsResponseDto
{
    public MyReviewsSummaryDto Summary { get; init; } = new();
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public bool HasMore { get; init; }
    public IReadOnlyList<MyReviewItemDto> Items { get; init; } = Array.Empty<MyReviewItemDto>();
}

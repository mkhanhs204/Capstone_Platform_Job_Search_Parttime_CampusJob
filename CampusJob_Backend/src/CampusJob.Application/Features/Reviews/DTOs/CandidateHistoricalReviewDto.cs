using System;
using System.Collections.Generic;

namespace CampusJob.Application.Features.Reviews.DTOs;

public record CandidateHistoricalReviewDto
{
    public long ReviewId { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public long JobId { get; init; }
    public string JobTitle { get; init; } = string.Empty;
    public string CompanyName { get; init; } = string.Empty;
    public string? CompanyLogoUrl { get; init; }
    public bool IsCompanyVerified { get; init; }
    public bool IsCurrentRecruiter { get; init; }
}

public record CandidateHistoricalReviewsResponseDto
{
    public double? AverageRating { get; init; }
    public int TotalReviewsCount { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public bool HasMore { get; init; }
    public IReadOnlyList<CandidateHistoricalReviewDto> Reviews { get; init; } = Array.Empty<CandidateHistoricalReviewDto>();
}

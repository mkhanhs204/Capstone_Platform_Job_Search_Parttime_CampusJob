namespace CampusJob.Application.Features.Reviews.DTOs;

public sealed class ReviewDto
{
    public long Id { get; init; }
    public long ApplicationId { get; init; }
    public long JobId { get; init; }
    public string JobTitle { get; init; } = string.Empty;
    public string RecruiterId { get; init; } = string.Empty;
    public string? RecruiterName { get; init; }
    public string? CompanyName { get; init; }
    public string JobSeekerId { get; init; } = string.Empty;
    public string? JobSeekerName { get; init; }
    public sbyte Rating { get; init; }
    public string? Comment { get; init; }
    public bool IsHidden { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}

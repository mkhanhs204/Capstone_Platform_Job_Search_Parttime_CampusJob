namespace CampusJob.Application.Features.Reviews.Queries.GetReviews;

public sealed class GetReviewsQuery
{
    public long? AfterId { get; set; }
    public int Limit { get; set; } = 10;
    public int? Rating { get; set; }
    public bool? IsHidden { get; set; }
    public string? RecruiterId { get; set; }
    public string? JobSeekerId { get; set; }
    public long? JobId { get; set; }
}

namespace CampusJob.Application.Features.Reviews.Queries.GetMyReviews;

public record GetMyReviewsQuery
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? StatusFilter { get; init; }

    public GetMyReviewsQuery() { }

    public GetMyReviewsQuery(int pageNumber = 1, int pageSize = 20, string? statusFilter = null)
    {
        PageNumber = pageNumber;
        PageSize = pageSize;
        StatusFilter = statusFilter;
    }
}

// File: src/CampusJob.Application/Features/Reviews/Queries/GetCandidateHistoricalReviews/GetCandidateHistoricalReviewsQuery.cs
namespace CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;

public record GetCandidateHistoricalReviewsQuery
{
    public long JobId { get; init; }
    public long ApplicationId { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    public GetCandidateHistoricalReviewsQuery() { }
    public GetCandidateHistoricalReviewsQuery(long jobId, long applicationId, int pageNumber = 1, int pageSize = 20)
        => (JobId, ApplicationId, PageNumber, PageSize) = (jobId, applicationId, pageNumber, pageSize);
}

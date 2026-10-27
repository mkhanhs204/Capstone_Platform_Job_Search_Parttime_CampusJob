using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Reviews.DTOs;

namespace CampusJob.Application.Features.Reviews.Queries.GetReviews;

public sealed class GetReviewsHandler(IReviewRepository reviews)
{
    public async Task<Result<ReviewsResponseDto>> HandleAsync(
        GetReviewsQuery query,
        string currentUserId,
        bool isManager,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        if (!isManager)
            throw new AppException(ErrorCode.ReviewForbidden);
        if (query.Limit < 1 || query.Limit > 50 || query.AfterId is <= 0)
            throw new AppException(ErrorCode.ReviewPaginationInvalid);
        if (query.Rating is < 1 or > 5)
            throw new AppException(ErrorCode.ReviewRatingInvalid);
        if (query.JobId is <= 0 || InvalidUserId(query.RecruiterId) || InvalidUserId(query.JobSeekerId))
            throw new AppException(ErrorCode.ReviewFilterInvalid);

        var rows = await reviews.GetReviewsAsync(
            query.AfterId, query.Limit + 1, query.Rating, query.IsHidden,
            query.RecruiterId?.Trim(), query.JobSeekerId?.Trim(), query.JobId, cancellationToken);
        var items = rows.Take(query.Limit).ToList();
        var hasMore = rows.Count > query.Limit;

        return Result<ReviewsResponseDto>.Success(new()
        {
            Items = items,
            HasMore = hasMore,
            NextAfterId = hasMore ? items.Last().Id : null
        });
    }

    private static bool InvalidUserId(string? id) =>
        id is not null && (string.IsNullOrWhiteSpace(id) || id.Trim().Length > 50);
}

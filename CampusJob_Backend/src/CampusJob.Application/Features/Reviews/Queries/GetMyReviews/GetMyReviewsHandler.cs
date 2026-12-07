using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Reviews.DTOs;

namespace CampusJob.Application.Features.Reviews.Queries.GetMyReviews;

public sealed class GetMyReviewsHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IReviewRepository _reviewRepository;
    private readonly IApplicationRepository _applicationRepository;

    public GetMyReviewsHandler(
        ICurrentUser currentUser,
        IReviewRepository reviewRepository,
        IApplicationRepository applicationRepository)
    {
        _currentUser = currentUser;
        _reviewRepository = reviewRepository;
        _applicationRepository = applicationRepository;
    }

    public async Task<Result<MyReviewsResponseDto>> HandleAsync(
        GetMyReviewsQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize switch
        {
            < 1 => 20,
            > 50 => 50,
            _ => query.PageSize
        };

        var normalizedFilter = string.IsNullOrWhiteSpace(query.StatusFilter)
            ? "ALL"
            : query.StatusFilter.Trim().ToUpperInvariant();

        if (normalizedFilter is not ("ALL" or "VISIBLE" or "DISPUTED" or "HIDDEN"))
            normalizedFilter = "ALL";

        var allItems = await _reviewRepository.GetMyReviewsAsync(userId, cancellationToken);
        var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync([userId], cancellationToken);
        reputationMap.TryGetValue(userId, out var rep);

        var hiddenCount = allItems.Count(x => x.IsHidden);
        var disputedCount = allItems.Count(x => !x.IsHidden && x.DisputeStatus is "PENDING" or "IN_REVIEW");
        var visibleCount = allItems.Count(x => !x.IsHidden && x.DisputeStatus is not ("PENDING" or "IN_REVIEW"));

        IEnumerable<MyReviewItemDto> filtered = normalizedFilter switch
        {
            "VISIBLE" => allItems.Where(x => !x.IsHidden && x.DisputeStatus is not ("PENDING" or "IN_REVIEW")),
            "DISPUTED" => allItems.Where(x => !x.IsHidden && x.DisputeStatus is "PENDING" or "IN_REVIEW"),
            "HIDDEN" => allItems.Where(x => x.IsHidden),
            _ => allItems
        };

        var skip = (pageNumber - 1) * pageSize;
        var paged = filtered.Skip(skip).Take(pageSize + 1).ToList();
        var hasMore = paged.Count > pageSize;
        if (hasMore)
            paged.RemoveAt(paged.Count - 1);

        var response = new MyReviewsResponseDto
        {
            Summary = new MyReviewsSummaryDto
            {
                AverageRating = rep.AverageRating,
                TotalReviewsCount = rep.TotalReviews,
                IsEligibleForAiScreening = rep.TotalReviews >= CandidateReviewPolicy.MinimumReviewsForAiScreening,
                CompletedCountAllTime = rep.CompletedCount,
                NoShowCountLast12Months = rep.NoShowCount,
                VisibleCount = visibleCount,
                DisputedCount = disputedCount,
                HiddenCount = hiddenCount
            },
            PageNumber = pageNumber,
            PageSize = pageSize,
            HasMore = hasMore,
            Items = paged
        };

        return Result<MyReviewsResponseDto>.Success(response);
    }
}

using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IReviewRepository
{
    Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(
        long? afterId,
        int take,
        int? rating,
        bool? isHidden,
        string? recruiterId,
        string? jobSeekerId,
        long? jobId,
        CancellationToken cancellationToken = default);
    Task<bool> ExistsByApplicationIdAsync(long applicationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task AddAsync(Review review, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<Review?> GetByIdAsync(long reviewId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<ReviewDto?> GetReviewDtoByIdAsync(long reviewId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
        string jobSeekerId,
        string currentRecruiterId,
        int? take = null,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();

    Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
        string jobSeekerId,
        string currentRecruiterId,
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        GetCandidateHistoricalReviewsAsync(jobSeekerId, currentRecruiterId, take, cancellationToken);

    Task<IReadOnlyList<MyReviewItemDto>> GetMyReviewsAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MyReviewItemDto>>(Array.Empty<MyReviewItemDto>());
}

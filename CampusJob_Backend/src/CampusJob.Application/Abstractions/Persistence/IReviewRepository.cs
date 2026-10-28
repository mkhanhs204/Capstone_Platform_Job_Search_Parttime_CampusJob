using CampusJob.Application.Features.Reviews.DTOs;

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
}

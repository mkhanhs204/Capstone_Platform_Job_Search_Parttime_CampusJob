namespace CampusJob.Application.Features.Reviews.DTOs;

public sealed class ReviewsResponseDto
{
    public IReadOnlyList<ReviewDto> Items { get; init; } = Array.Empty<ReviewDto>();
    public bool HasMore { get; init; }
    public long? NextAfterId { get; init; }
}

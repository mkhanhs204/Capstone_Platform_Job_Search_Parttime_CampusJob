namespace CampusJob.Application.Features.Moderation.DTOs;

public sealed class ModerationJobsResponseDto
{
    public IReadOnlyList<ModerationDto> Items { get; init; } = Array.Empty<ModerationDto>();
    public bool HasMore { get; init; }
    public long? NextAfterId { get; init; }
}

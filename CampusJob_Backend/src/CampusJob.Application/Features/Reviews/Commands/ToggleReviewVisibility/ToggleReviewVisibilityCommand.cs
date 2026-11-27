namespace CampusJob.Application.Features.Reviews.Commands.ToggleReviewVisibility;

public sealed record ToggleReviewVisibilityCommand(
    long ReviewId,
    bool IsHidden,
    string? Reason = null);

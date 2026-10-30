namespace CampusJob.Application.Features.AIModerationPolicies.DTOs;

public record AIModerationSummaryDto(int TotalPolicies, int ActivePolicies, int ActionsLast7Days,
    int ActionsPrevious7Days, int FlaggedContent, int PendingContent, int HighConfidencePending);

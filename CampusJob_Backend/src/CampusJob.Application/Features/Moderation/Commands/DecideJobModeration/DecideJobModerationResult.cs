namespace CampusJob.Application.Features.Moderation.Commands.DecideJobModeration;

public sealed record DecideJobModerationResult(
    long Id,
    string ManagerModerationStatus,
    string Status,
    bool IsHidden,
    bool QuotaRefunded,
    string? RefundedQuotaType,
    bool WarningIssued,
    int WarningCount,
    int MaxWarnings,
    bool AccountLocked,
    string Message
);

public sealed record DecideJobModerationOutcome(
    bool IsNotFound,
    string? ValidationError,
    DecideJobModerationResult? Data
)
{
    public bool IsSuccess => !IsNotFound && ValidationError is null && Data is not null;

    public static DecideJobModerationOutcome NotFound(string message) => new(true, message, null);
    public static DecideJobModerationOutcome BadRequest(string message) => new(false, message, null);
    public static DecideJobModerationOutcome Success(DecideJobModerationResult data) => new(false, null, data);
}

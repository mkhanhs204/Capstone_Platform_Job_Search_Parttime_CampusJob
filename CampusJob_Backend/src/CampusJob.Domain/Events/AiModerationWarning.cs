using CampusJob.Domain.Common;

namespace CampusJob.Domain.Events;

public sealed record AiModerationWarning(string Reason, long[] RuleIds, DateTime OccurredOnUtc) : IDomainEvent
{
    public static string JobKey(long id) => $"ai-warning:job:{id}";
    public static string PostKey(long id) => $"ai-warning:post:{id}";
}

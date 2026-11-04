using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum PostModerationStatus
{
    [EnumMember(Value = "NOT_ANALYZED")] NotAnalyzed,
    [EnumMember(Value = "PASSED")] Passed,
    [EnumMember(Value = "FLAGGED")] Flagged,
    [EnumMember(Value = "PENDING_REVIEW")] PendingReview,
    [EnumMember(Value = "HIDDEN")] Hidden
}

using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ModerationRuleModerationAction
{
    [EnumMember(Value = "FLAG")]
    Flag = 0,
    [EnumMember(Value = "HIDE")]
    Hide = 1,
    [EnumMember(Value = "PENDING_REVIEW")]
    PendingReview = 2
}

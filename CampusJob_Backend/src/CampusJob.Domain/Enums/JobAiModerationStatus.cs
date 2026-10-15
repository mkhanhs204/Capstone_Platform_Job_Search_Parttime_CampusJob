using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum JobAiModerationStatus
{
    [EnumMember(Value = "PENDING")]
    Pending = 0,
    [EnumMember(Value = "APPROVED")]
    Approved = 1,
    [EnumMember(Value = "FLAGGED")]
    Flagged = 2,
    [EnumMember(Value = "REJECTED")]
    Rejected = 3
}

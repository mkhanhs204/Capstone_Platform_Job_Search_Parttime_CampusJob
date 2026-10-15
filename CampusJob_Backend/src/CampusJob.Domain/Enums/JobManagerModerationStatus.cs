using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum JobManagerModerationStatus
{
    [EnumMember(Value = "NOT_REQUIRED")]
    NotRequired = 0,
    [EnumMember(Value = "PENDING")]
    Pending = 1,
    [EnumMember(Value = "APPROVED")]
    Approved = 2,
    [EnumMember(Value = "REJECTED")]
    Rejected = 3,
    [EnumMember(Value = "CHANGES_REQUESTED")]
    ChangesRequested = 4
}

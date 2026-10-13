using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum AccountStatus
{
    [EnumMember(Value = "PENDING_VERIFICATION")]
    PendingVerification = 0,
    [EnumMember(Value = "ACTIVE")]
    Active = 1,
    [EnumMember(Value = "SUSPENDED")]
    Suspended = 2,
    [EnumMember(Value = "BLOCKED")]
    Blocked = 3,
    [EnumMember(Value = "DEACTIVATED")]
    Deactivated = 4
}

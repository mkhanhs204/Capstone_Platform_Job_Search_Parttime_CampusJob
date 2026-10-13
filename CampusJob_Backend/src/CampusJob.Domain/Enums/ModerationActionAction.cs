using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ModerationActionAction
{
    [EnumMember(Value = "APPROVE")]
    Approve = 0,
    [EnumMember(Value = "REJECT")]
    Reject = 1,
    [EnumMember(Value = "HIDE")]
    Hide = 2,
    [EnumMember(Value = "SHOW")]
    Show = 3,
    [EnumMember(Value = "BLOCK")]
    Block = 4,
    [EnumMember(Value = "UNBLOCK")]
    Unblock = 5,
    [EnumMember(Value = "CHANGE_ACCOUNT_STATUS")]
    ChangeAccountStatus = 6
}

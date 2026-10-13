using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ModerationActionContentType
{
    [EnumMember(Value = "JOB")]
    Job = 0,
    [EnumMember(Value = "POST")]
    Post = 1,
    [EnumMember(Value = "COMMENT")]
    Comment = 2,
    [EnumMember(Value = "REVIEW")]
    Review = 3,
    [EnumMember(Value = "USER")]
    User = 4
}

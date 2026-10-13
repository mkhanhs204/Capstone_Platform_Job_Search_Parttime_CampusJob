using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ReportTargetType
{
    [EnumMember(Value = "USER")]
    User = 0,
    [EnumMember(Value = "JOB")]
    Job = 1,
    [EnumMember(Value = "APPLICATION")]
    Application = 2,
    [EnumMember(Value = "REVIEW")]
    Review = 3,
    [EnumMember(Value = "POST")]
    Post = 4,
    [EnumMember(Value = "COMMENT")]
    Comment = 5
}

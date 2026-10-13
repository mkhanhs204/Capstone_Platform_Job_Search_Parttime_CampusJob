using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum PostType
{
    [EnumMember(Value = "EXPERIENCE")]
    Experience = 0,
    [EnumMember(Value = "TIP")]
    Tip = 1,
    [EnumMember(Value = "WARNING")]
    Warning = 2
}

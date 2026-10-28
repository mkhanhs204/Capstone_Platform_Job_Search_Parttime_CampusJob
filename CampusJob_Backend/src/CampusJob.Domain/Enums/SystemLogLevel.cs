using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum SystemLogLevel
{
    [EnumMember(Value = "INFORMATION")]
    Information = 0,
    [EnumMember(Value = "WARNING")]
    Warning = 1,
    [EnumMember(Value = "ERROR")]
    Error = 2,
    [EnumMember(Value = "CRITICAL")]
    Critical = 3
}

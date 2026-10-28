using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum SystemLogCategory
{
    [EnumMember(Value = "SYSTEM")]
    System = 0,
    [EnumMember(Value = "AUTHENTICATION")]
    Authentication = 1,
    [EnumMember(Value = "DATA_CHANGE")]
    DataChange = 2,
    [EnumMember(Value = "SECURITY")]
    Security = 3
}

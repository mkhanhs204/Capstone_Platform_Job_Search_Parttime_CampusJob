using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum Gender
{
    [EnumMember(Value = "MALE")]
    Male = 0,
    [EnumMember(Value = "FEMALE")]
    Female = 1,
    [EnumMember(Value = "OTHER")]
    Other = 2
}

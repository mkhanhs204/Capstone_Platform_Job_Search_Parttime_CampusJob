using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ProficiencyLevel
{
    [EnumMember(Value = "BEGINNER")]
    Beginner = 0,
    [EnumMember(Value = "INTERMEDIATE")]
    Intermediate = 1,
    [EnumMember(Value = "ADVANCED")]
    Advanced = 2
}

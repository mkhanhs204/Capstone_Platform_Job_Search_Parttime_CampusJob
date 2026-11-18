using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum RecruiterEmployerType
{
    [EnumMember(Value = "INDIVIDUAL")]
    Individual = 0,

    [EnumMember(Value = "HOUSEHOLD_STORE")]
    HouseholdStore = 1,

    [EnumMember(Value = "ENTERPRISE")]
    Enterprise = 2
}

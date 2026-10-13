using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ScheduleDay
{
    [EnumMember(Value = "MONDAY")]
    Monday = 0,
    [EnumMember(Value = "TUESDAY")]
    Tuesday = 1,
    [EnumMember(Value = "WEDNESDAY")]
    Wednesday = 2,
    [EnumMember(Value = "THURSDAY")]
    Thursday = 3,
    [EnumMember(Value = "FRIDAY")]
    Friday = 4,
    [EnumMember(Value = "SATURDAY")]
    Saturday = 5,
    [EnumMember(Value = "SUNDAY")]
    Sunday = 6
}

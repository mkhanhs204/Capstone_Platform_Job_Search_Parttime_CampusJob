using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum EmploymentType
{
    [EnumMember(Value = "FULL_TIME")] FullTime = 0,
    [EnumMember(Value = "PART_TIME")] PartTime = 1,
    [EnumMember(Value = "INTERNSHIP")] Internship = 2,
    [EnumMember(Value = "VOLUNTEER")] Volunteer = 3,
    [EnumMember(Value = "OTHER")] Other = 4
}

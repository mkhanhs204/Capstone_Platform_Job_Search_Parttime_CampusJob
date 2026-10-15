using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum UserRole
{
    [EnumMember(Value = "ADMIN")]
    Admin = 0,
    [EnumMember(Value = "MANAGER")]
    Manager = 1,
    [EnumMember(Value = "JOBSEEKER")]
    JobSeeker = 2,
    [EnumMember(Value = "RECRUITER")]
    Recruiter = 3
}

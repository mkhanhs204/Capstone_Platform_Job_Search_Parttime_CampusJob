using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ReportStatus
{
    [EnumMember(Value = "PENDING")]
    Pending = 0,
    [EnumMember(Value = "IN_REVIEW")]
    InReview = 1,
    [EnumMember(Value = "ACCEPTED")]
    Accepted = 2,
    [EnumMember(Value = "REJECTED")]
    Rejected = 3,
    [EnumMember(Value = "RESOLVED")]
    Resolved = 4
}

using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum RecruiterVerificationStatus
{
    [EnumMember(Value = "UNVERIFIED")]
    Unverified = 0,

    [EnumMember(Value = "PENDING_REVIEW")]
    PendingReview = 1,

    [EnumMember(Value = "VERIFIED")]
    Verified = 2,

    [EnumMember(Value = "CHANGES_REQUESTED")]
    ChangesRequested = 3,

    [EnumMember(Value = "REJECTED")]
    Rejected = 4,

    [EnumMember(Value = "REVOKED")]
    Revoked = 5
}

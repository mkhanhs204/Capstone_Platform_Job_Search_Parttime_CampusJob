using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ApplicationStatus
{
    [EnumMember(Value = "PENDING")]
    Pending = 0,
    [EnumMember(Value = "OFFERED")]
    Offered = 1,
    [EnumMember(Value = "CONFIRMED")]
    Confirmed = 2,
    [EnumMember(Value = "DECLINED")]
    Declined = 3,
    [EnumMember(Value = "OFFER_EXPIRED")]
    OfferExpired = 4,
    [EnumMember(Value = "CANCELLED_CONFLICT")]
    CancelledConflict = 5,
    [EnumMember(Value = "REJECTED")]
    Rejected = 6,
    [EnumMember(Value = "WITHDRAWN")]
    Withdrawn = 7,
    [EnumMember(Value = "COMPLETED")]
    Completed = 8,
    [EnumMember(Value = "NO_SHOW")]
    NoShow = 9
}

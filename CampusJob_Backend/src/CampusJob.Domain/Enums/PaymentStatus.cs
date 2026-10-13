using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum PaymentStatus
{
    [EnumMember(Value = "PENDING")]
    Pending = 0,
    [EnumMember(Value = "PAID")]
    Paid = 1,
    [EnumMember(Value = "CANCELLED")]
    Cancelled = 2,
    [EnumMember(Value = "FAILED")]
    Failed = 3
}

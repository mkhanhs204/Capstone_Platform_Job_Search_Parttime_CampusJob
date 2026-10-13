using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum NotificationOutboxDeliveryStatus
{
    [EnumMember(Value = "PENDING")]
    Pending = 0,
    [EnumMember(Value = "PROCESSING")]
    Processing = 1,
    [EnumMember(Value = "SENT")]
    Sent = 2,
    [EnumMember(Value = "FAILED")]
    Failed = 3
}

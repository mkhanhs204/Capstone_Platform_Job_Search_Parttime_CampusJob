using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum JobStatus
{
    [EnumMember(Value = "DRAFT")]
    Draft = 0,
    [EnumMember(Value = "OPEN")]
    Open = 1,
    [EnumMember(Value = "CLOSED")]
    Closed = 2,
    [EnumMember(Value = "EXPIRED")]
    Expired = 3
}

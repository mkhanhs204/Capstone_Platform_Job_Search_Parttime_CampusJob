using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum RestoreHistoryStatus
{
    [EnumMember(Value = "RUNNING")]
    Running = 0,
    [EnumMember(Value = "COMPLETED")]
    Completed = 1,
    [EnumMember(Value = "FAILED")]
    Failed = 2,
    [EnumMember(Value = "QUEUED")]
    Queued = 3
}

using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum BackupRecordStatus
{
    [EnumMember(Value = "CREATING")]
    Creating = 0,
    [EnumMember(Value = "COMPLETED")]
    Completed = 1,
    [EnumMember(Value = "FAILED")]
    Failed = 2,
    [EnumMember(Value = "DELETED")]
    Deleted = 3,
    [EnumMember(Value = "QUEUED")]
    Queued = 4
}

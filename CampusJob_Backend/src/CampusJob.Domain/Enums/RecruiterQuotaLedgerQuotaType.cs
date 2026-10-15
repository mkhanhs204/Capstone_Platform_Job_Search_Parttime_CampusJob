using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum RecruiterQuotaLedgerQuotaType
{
    [EnumMember(Value = "NORMAL")]
    Normal = 0,
    [EnumMember(Value = "URGENT")]
    Urgent = 1
}

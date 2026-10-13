using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum CriteriaMatchStatus
{
    [EnumMember(Value = "MATCH")]
    Match = 0,
    [EnumMember(Value = "NO_MATCH")]
    NoMatch = 1,
    [EnumMember(Value = "UNKNOWN")]
    Unknown = 2
}

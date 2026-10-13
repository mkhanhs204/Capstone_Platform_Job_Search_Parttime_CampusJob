using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum ProfileVisibility
{
    [EnumMember(Value = "PUBLIC")]
    Public = 0,
    [EnumMember(Value = "HIDDEN")]
    Hidden = 1
}

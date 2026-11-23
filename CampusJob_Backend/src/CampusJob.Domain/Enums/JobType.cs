using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace CampusJob.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum JobType
{
    [EnumMember(Value = "SPECIFIC_SHIFT")]
    SpecificShift = 1,

    [EnumMember(Value = "RECURRING_PARTTIME")]
    RecurringParttime = 2,

    [EnumMember(Value = "PROJECT_DEADLINE")]
    ProjectDeadline = 3
}

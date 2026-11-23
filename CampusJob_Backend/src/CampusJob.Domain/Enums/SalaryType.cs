using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace CampusJob.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SalaryType
{
    [EnumMember(Value = "HOURLY")]
    Hourly = 0,

    [EnumMember(Value = "SHIFT")]
    Shift = 1,

    [EnumMember(Value = "DAILY")]
    Daily = 2,

    [EnumMember(Value = "MONTHLY")]
    Monthly = 3,

    [EnumMember(Value = "PROJECT")]
    Project = 4
}

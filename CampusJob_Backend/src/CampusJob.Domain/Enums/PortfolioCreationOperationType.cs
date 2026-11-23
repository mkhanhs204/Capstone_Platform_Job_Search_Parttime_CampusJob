using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace CampusJob.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PortfolioCreationOperationType
{
    [EnumMember(Value = "LINK")]
    Link = 1,

    [EnumMember(Value = "FILE")]
    File = 2
}

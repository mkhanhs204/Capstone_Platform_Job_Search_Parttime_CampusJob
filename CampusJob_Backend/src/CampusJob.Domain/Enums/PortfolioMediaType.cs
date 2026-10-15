using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum PortfolioMediaType
{
    [EnumMember(Value = "IMAGE")]
    Image = 0,
    [EnumMember(Value = "VIDEO")]
    Video = 1,
    [EnumMember(Value = "LINK")]
    Link = 2
}

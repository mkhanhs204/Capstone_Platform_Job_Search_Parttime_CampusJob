using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace CampusJob.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum JobLocationSource
{
    [EnumMember(Value = "LEGACY_UNVERIFIED")]
    LegacyUnverified = 0,

    [EnumMember(Value = "RECRUITER_CONFIRMED_PIN")]
    RecruiterConfirmedPin = 1,

    [EnumMember(Value = "GEOCODED_ADDRESS")]
    GeocodedAddress = 2,

    [EnumMember(Value = "FALLBACK_COORDINATE")]
    FallbackCoordinate = 3
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum JobAreaResolutionSource
{
    [EnumMember(Value = "UNRESOLVED")]
    Unresolved = 0,

    [EnumMember(Value = "POLYGON")]
    Polygon = 1,

    [EnumMember(Value = "REVERSE_GEOCODE")]
    ReverseGeocode = 2,

    [EnumMember(Value = "TEXT_MATCH")]
    TextMatch = 3,

    [EnumMember(Value = "MANUAL")]
    Manual = 4
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum JobLocationOrigin
{
    Unchanged = 0,
    RecruiterConfirmedPin = 1,
    GeocodedAddress = 2,
    FallbackCoordinate = 3
}

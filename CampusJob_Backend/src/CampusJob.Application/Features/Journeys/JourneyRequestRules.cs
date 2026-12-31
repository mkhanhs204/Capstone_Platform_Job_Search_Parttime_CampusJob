using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Journeys.DTOs;

namespace CampusJob.Application.Features.Journeys;

/// <summary>Kiểm tra đầu vào dùng chung cho các API hành trình.</summary>
internal static class JourneyRequestRules
{
    public static void ValidateOrigin(JourneyOriginInputDto? origin, IDictionary<string, string[]> errors)
    {
        if (origin is null ||
            !double.IsFinite(origin.Latitude) ||
            !double.IsFinite(origin.Longitude) ||
            origin.Latitude is < -90 or > 90 ||
            origin.Longitude is < -180 or > 180 ||
            (Math.Abs(origin.Latitude) < 0.0001 && Math.Abs(origin.Longitude) < 0.0001))
        {
            errors["Origin"] = ["Tọa độ điểm xuất phát không hợp lệ."];
        }
    }

    public static void ValidateBufferMinutes(int bufferMinutes, IDictionary<string, string[]> errors)
    {
        if (bufferMinutes is < 0 or > 180)
        {
            errors["BufferMinutes"] = ["Phút dự phòng phải từ 0 đến 180 phút."];
        }
    }

    public static void ParseTravelMode(
        string? value,
        IDictionary<string, string[]> errors,
        out RouteTravelMode travelMode,
        out string normalizedMode)
    {
        travelMode = RouteTravelMode.Moto;
        normalizedMode = "moto";

        switch ((value ?? "moto").Trim().ToLowerInvariant())
        {
            case "moto":
            case "motorbike":
            case "motorcycle":
                break;
            case "walk":
            case "walking":
            case "foot":
                travelMode = RouteTravelMode.Walk;
                normalizedMode = "walk";
                break;
            default:
                errors["TravelMode"] = ["Phương tiện chỉ hỗ trợ 'moto' (xe máy) hoặc 'walk' (đi bộ)."];
                break;
        }
    }

    /// <summary>Đọc "slot:12" hoặc "recurring:7"; sai dạng hoặc mã không dương thì null.</summary>
    public static long? TryParsePrefixedId(string? shiftRef, string prefix)
    {
        if (string.IsNullOrWhiteSpace(shiftRef)) return null;
        var trimmed = shiftRef.Trim();
        if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        return long.TryParse(trimmed[prefix.Length..], out var id) && id > 0 ? id : null;
    }
}

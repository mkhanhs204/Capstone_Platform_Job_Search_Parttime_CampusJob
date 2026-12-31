namespace CampusJob.Infrastructure.Integrations.TomTom;

/// <summary>Tự ghép chỉ dẫn tiếng Việt từ mã thao tác: TomTom vẫn trả tiếng Anh khi yêu cầu vi-VN.</summary>
public static class TomTomInstructionFormatter
{
    public static string Format(string? maneuver, string? street)
    {
        var code = maneuver?.Trim().ToUpperInvariant() ?? string.Empty;
        var road = street?.Trim() ?? string.Empty;

        if (code.StartsWith("ROUNDABOUT_", StringComparison.Ordinal))
            return Pick(road, "Qua vòng xuyến, ra ", "Đi qua vòng xuyến");

        return code switch
        {
            "DEPART" => Pick(road, "Xuất phát trên ", "Xuất phát"),
            "TURN_LEFT" => Pick(road, "Rẽ trái vào ", "Rẽ trái"),
            "TURN_RIGHT" => Pick(road, "Rẽ phải vào ", "Rẽ phải"),
            "SHARP_LEFT" => Pick(road, "Rẽ ngoặt trái vào ", "Rẽ ngoặt trái"),
            "SHARP_RIGHT" => Pick(road, "Rẽ ngoặt phải vào ", "Rẽ ngoặt phải"),
            "BEAR_LEFT" => Pick(road, "Chếch trái vào ", "Chếch trái"),
            "BEAR_RIGHT" => Pick(road, "Chếch phải vào ", "Chếch phải"),
            "KEEP_LEFT" => Pick(road, "Đi bên trái vào ", "Đi bên trái"),
            "KEEP_RIGHT" => Pick(road, "Đi bên phải vào ", "Đi bên phải"),
            "STRAIGHT" or "FOLLOW" => Pick(road, "Đi thẳng theo ", "Đi thẳng"),
            "MAKE_UTURN" => Pick(road, "Quay đầu vào ", "Quay đầu"),
            "TAKE_EXIT" => Pick(road, "Ra lối ", "Ra lối kế tiếp"),
            "ARRIVE_LEFT" => "Đến nơi, điểm đến bên trái",
            "ARRIVE_RIGHT" => "Đến nơi, điểm đến bên phải",
            _ when code.StartsWith("ARRIVE", StringComparison.Ordinal) => "Đã đến nơi",
            _ => Pick(road, "Đi tiếp vào ", "Đi tiếp")
        };
    }

    private static string Pick(string road, string withRoadPrefix, string withoutRoad) =>
        road.Length > 0 ? withRoadPrefix + road : withoutRoad;
}

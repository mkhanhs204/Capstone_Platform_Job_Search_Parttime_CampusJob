using System.Text;

namespace CampusJob.Application.Common.Geo;

/// <summary>Mã hóa tuyến đường theo thuật toán Google polyline, độ chính xác 5 chữ số.</summary>
public static class PolylineCodec
{
    private const double Factor = 1e5;

    public static string Encode(IReadOnlyList<(double Latitude, double Longitude)> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var output = new StringBuilder();
        long previousLatitude = 0;
        long previousLongitude = 0;

        foreach (var (latitude, longitude) in points)
        {
            var scaledLatitude = (long)Math.Round(latitude * Factor, MidpointRounding.AwayFromZero);
            var scaledLongitude = (long)Math.Round(longitude * Factor, MidpointRounding.AwayFromZero);

            EncodeValue(output, scaledLatitude - previousLatitude);
            EncodeValue(output, scaledLongitude - previousLongitude);

            previousLatitude = scaledLatitude;
            previousLongitude = scaledLongitude;
        }

        return output.ToString();
    }

    /// <summary>Chuỗi hỏng hoặc bị cắt thì trả các điểm đọc được trước chỗ hỏng.</summary>
    public static IReadOnlyList<(double Latitude, double Longitude)> Decode(string? encoded)
    {
        var points = new List<(double Latitude, double Longitude)>();
        if (string.IsNullOrEmpty(encoded))
            return points;

        var index = 0;
        long latitude = 0;
        long longitude = 0;

        while (index < encoded.Length)
        {
            if (!TryDecodeValue(encoded, ref index, out var deltaLatitude) ||
                !TryDecodeValue(encoded, ref index, out var deltaLongitude))
                break;

            latitude += deltaLatitude;
            longitude += deltaLongitude;
            points.Add((latitude / Factor, longitude / Factor));
        }

        return points;
    }

    private static void EncodeValue(StringBuilder output, long value)
    {
        var shifted = value < 0 ? ~(value << 1) : value << 1;
        while (shifted >= 0x20)
        {
            output.Append((char)((0x20 | (shifted & 0x1f)) + 63));
            shifted >>= 5;
        }

        output.Append((char)(shifted + 63));
    }

    private static bool TryDecodeValue(string encoded, ref int index, out long value)
    {
        value = 0;
        long result = 0;
        var shift = 0;

        while (index < encoded.Length && shift < 60)
        {
            var chunk = encoded[index++] - 63;
            if (chunk < 0)
                return false;

            result |= (long)(chunk & 0x1f) << shift;
            if (chunk < 0x20)
            {
                value = (result & 1) != 0 ? ~(result >> 1) : result >> 1;
                return true;
            }

            shift += 5;
        }

        return false;
    }
}

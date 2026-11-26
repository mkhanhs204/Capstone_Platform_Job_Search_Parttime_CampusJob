using System.Globalization;
using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.JobDiscovery;

public static class JobDiscoveryLocationRules
{
    public const double TrackAsiaFallbackLat = 10.77099;
    public const double TrackAsiaFallbackLng = 106.68111;

    public const double DefaultFallbackLat = 21.0134;
    public const double DefaultFallbackLng = 105.5253;

    public const double MaxViewportDiagonalKm = 350.0;
    public const double MaxRadiusKm = 50.0;
    public const double RadiusEpsilonKm = 1e-9;

    public static bool IsMappableOnsiteJob(Job job)
    {
        if (job is null || job.IsRemote || job.Location is null)
            return false;

        // BR-JMAP-01 (Mốc 2): Loại bỏ dứt khoát tin có nguồn tọa độ FALLBACK_COORDINATE
        if (job.LocationSource == JobLocationSource.FallbackCoordinate)
            return false;

        var lat = job.Location.Y;
        var lng = job.Location.X;

        if (double.IsNaN(lat) || double.IsInfinity(lat) || double.IsNaN(lng) || double.IsInfinity(lng))
            return false;

        if (Math.Abs(lat) < 1e-6 && Math.Abs(lng) < 1e-6)
            return false;

        if (lat is < -90.0 or > 90.0 || lng is < -180.0 or > 180.0)
            return false;

        // Vẫn giữ lớp phòng vệ 2 cho các bản ghi chưa kiểm toán mang tọa độ fallback cố định
        if (job.LocationSource == JobLocationSource.LegacyUnverified &&
            IsKnownFallbackForAddress(lat, lng, job.Address))
        {
            return false;
        }

        return true;
    }

    public static bool IsKnownFallbackForAddress(double lat, double lng, string? address)
    {
        var addr = address ?? string.Empty;

        if (IsCloseTo(lat, lng, TrackAsiaFallbackLat, TrackAsiaFallbackLng))
        {
            if (!addr.Contains("Cao Thắng", StringComparison.OrdinalIgnoreCase) &&
                !addr.Contains("Cao Thang", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        if (IsCloseTo(lat, lng, DefaultFallbackLat, DefaultFallbackLng))
        {
            if (!addr.Contains("Hòa Lạc", StringComparison.OrdinalIgnoreCase) &&
                !addr.Contains("Hoa Lac", StringComparison.OrdinalIgnoreCase) &&
                !addr.Contains("Thạch Thất", StringComparison.OrdinalIgnoreCase) &&
                !addr.Contains("FPT", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// BR-JMAP-03: So sánh bán kính trên khoảng cách double gốc chưa làm tròn hiển thị.
    /// Chỉ cộng dung sai dấu phẩy động 1e-9 km (1 nanomet) để điểm nằm đúng mốc toán học 3.000 km không bị rớt do sai số IEEE-754,
    /// đồng thời loại chính xác 3.001 km (và 3.004 km vốn sẽ bị Math.Round(..., 2) làm tròn thành 3.00).
    /// </summary>
    public static bool IsWithinRadius(double rawDistanceKm, double radiusKm) =>
        rawDistanceKm <= radiusKm + RadiusEpsilonKm;

    public static ViewportBoundsDto ComputeRadiusBoundingBox(double centerLat, double centerLng, double radiusKm)
    {
        var paddedKm = radiusKm + 0.5;
        var latDelta = paddedKm / 110.574;
        var cosLat = Math.Max(0.1, Math.Cos(centerLat * (Math.PI / 180.0)));
        var lngDelta = paddedKm / (111.320 * cosLat);

        return new ViewportBoundsDto(
            MinLat: Math.Max(-90.0, centerLat - latDelta),
            MinLng: Math.Max(-180.0, centerLng - lngDelta),
            MaxLat: Math.Min(90.0, centerLat + latDelta),
            MaxLng: Math.Min(180.0, centerLng + lngDelta));
    }

    public static bool TryValidateRadius(RadiusCenterDto? radiusCenter, out string? errorMessage)
    {
        if (radiusCenter is null)
        {
            errorMessage = "Tâm và bán kính tìm kiếm (radiusCenter) là bắt buộc ở chế độ Quanh một điểm.";
            return false;
        }

        if (double.IsNaN(radiusCenter.Latitude) || double.IsInfinity(radiusCenter.Latitude) ||
            double.IsNaN(radiusCenter.Longitude) || double.IsInfinity(radiusCenter.Longitude) ||
            radiusCenter.Latitude is < -90.0 or > 90.0 ||
            radiusCenter.Longitude is < -180.0 or > 180.0 ||
            (Math.Abs(radiusCenter.Latitude) < 1e-6 && Math.Abs(radiusCenter.Longitude) < 1e-6))
        {
            errorMessage = "Tọa độ điểm xuất phát/tâm bán kính không hợp lệ.";
            return false;
        }

        if (double.IsNaN(radiusCenter.RadiusKm) || double.IsInfinity(radiusCenter.RadiusKm) ||
            radiusCenter.RadiusKm <= 0 || radiusCenter.RadiusKm > MaxRadiusKm)
        {
            errorMessage = $"Bán kính tìm kiếm phải nằm trong khoảng (0, {MaxRadiusKm:F0}] km.";
            return false;
        }

        errorMessage = null;
        return true;
    }

    public static bool IsInsideViewport(double latitude, double longitude, ViewportBoundsDto viewport) =>
        latitude >= viewport.MinLat &&
        latitude <= viewport.MaxLat &&
        longitude >= viewport.MinLng &&
        longitude <= viewport.MaxLng;

    public static bool TryValidateViewport(ViewportBoundsDto? viewport, out string? errorMessage)
    {
        if (viewport is null)
        {
            errorMessage = "Khung bản đồ (viewport) là bắt buộc khi tìm theo vùng đang nhìn.";
            return false;
        }

        if (double.IsNaN(viewport.MinLat) || double.IsNaN(viewport.MaxLat) ||
            double.IsNaN(viewport.MinLng) || double.IsNaN(viewport.MaxLng) ||
            double.IsInfinity(viewport.MinLat) || double.IsInfinity(viewport.MaxLat) ||
            double.IsInfinity(viewport.MinLng) || double.IsInfinity(viewport.MaxLng))
        {
            errorMessage = "Tọa độ khung bản đồ không hợp lệ.";
            return false;
        }

        if (viewport.MinLat < -90 || viewport.MaxLat > 90 || viewport.MinLat >= viewport.MaxLat ||
            viewport.MinLng < -180 || viewport.MaxLng > 180 || viewport.MinLng >= viewport.MaxLng)
        {
            errorMessage = "Giới hạn khung bản đồ không hợp lệ (yêu cầu MinLat < MaxLat và MinLng < MaxLng).";
            return false;
        }

        var sw = new GeoLocation(viewport.MinLat, viewport.MinLng);
        var ne = new GeoLocation(viewport.MaxLat, viewport.MaxLng);
        var diagonalKm = sw.CalculateDistanceKm(ne);
        if (diagonalKm > MaxViewportDiagonalKm)
        {
            errorMessage = $"Khung bản đồ quá rộng ({diagonalKm:F0} km > {MaxViewportDiagonalKm:F0} km). Vui lòng phóng to hơn hoặc lọc theo Tỉnh/Thành phố.";
            return false;
        }

        errorMessage = null;
        return true;
    }

    public static (double RoundedLat, double RoundedLng, string Key) BuildLocationKey(double latitude, double longitude)
    {
        var rLat = Math.Round(latitude, 4, MidpointRounding.AwayFromZero);
        var rLng = Math.Round(longitude, 4, MidpointRounding.AwayFromZero);
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{rLat:F4}:{rLng:F4}");
        return (rLat, rLng, key);
    }

    public static bool TryParseLocationKey(string? locationKey, out double roundedLat, out double roundedLng, out string normalizedKey)
    {
        roundedLat = 0;
        roundedLng = 0;
        normalizedKey = string.Empty;

        if (string.IsNullOrWhiteSpace(locationKey))
            return false;

        var parts = locationKey.Trim().Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
            return false;

        if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lng))
        {
            return false;
        }

        if (lat is < -90 or > 90 || lng is < -180 or > 180)
            return false;

        (roundedLat, roundedLng, normalizedKey) = BuildLocationKey(lat, lng);
        return true;
    }

    private static bool IsCloseTo(double lat1, double lng1, double lat2, double lng2) =>
        Math.Abs(lat1 - lat2) < 1e-4 && Math.Abs(lng1 - lng2) < 1e-4;
}

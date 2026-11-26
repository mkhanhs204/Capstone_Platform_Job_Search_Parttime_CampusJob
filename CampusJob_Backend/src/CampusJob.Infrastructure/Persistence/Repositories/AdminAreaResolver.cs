using System.Globalization;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class AdminAreaResolver : IAdminAreaResolver
{
    private static readonly string[] AdminPrefixes =
    [
        "thanh pho ",
        "tinh ",
        "quan ",
        "huyen ",
        "thi xa ",
        "phuong ",
        "xa ",
        "thi tran ",
        "dac khu ",
        "tp. ",
        "tp ",
        "q. ",
        "p. ",
    ];

    private readonly CampusJobDbContext _dbContext;
    private readonly ILocationService? _locationService;
    private readonly ILogger<AdminAreaResolver>? _logger;

    public AdminAreaResolver(
        CampusJobDbContext dbContext,
        ILocationService? locationService = null,
        ILogger<AdminAreaResolver>? logger = null)
    {
        _dbContext = dbContext;
        _locationService = locationService;
        _logger = logger;
    }

    public async Task<ResolvedJobAdminArea> ResolveJobAreaAsync(
        double latitude,
        double longitude,
        string? address,
        string? oldFormattedAddress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var provinces = await _dbContext.AdminProvinces
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            if (provinces.Count == 0)
            {
                return new ResolvedJobAdminArea(null, null, null, JobAreaResolutionSource.Unresolved);
            }

            var normAddr = Normalize(address);
            var normOld = Normalize(oldFormattedAddress);
            var combinedText = string.IsNullOrEmpty(normOld) ? normAddr : $"{normAddr} | {normOld}";

            // 1. Xác định tỉnh/thành theo văn bản hoặc khung tọa độ đô thị lớn
            string? provinceCode = MatchProvinceCode(provinces, combinedText, latitude, longitude);
            if (string.IsNullOrEmpty(provinceCode))
            {
                return new ResolvedJobAdminArea(null, null, null, JobAreaResolutionSource.Unresolved);
            }

            var wards = await _dbContext.AdminWards
                .AsNoTracking()
                .Where(w => w.ProvinceCode == provinceCode)
                .ToListAsync(cancellationToken);

            var legacyDistricts = await _dbContext.LegacyDistricts
                .AsNoTracking()
                .Where(d => d.ProvinceCode == provinceCode)
                .ToListAsync(cancellationToken);

            var mappings = await _dbContext.WardLegacyDistricts
                .AsNoTracking()
                .Where(m => wards.Select(w => w.Code).Contains(m.WardCode))
                .ToListAsync(cancellationToken);

            var legacyBareNames = legacyDistricts
                .Select(d => StripAdminPrefix(Normalize(d.Name)))
                .Where(n => n.Length >= 2)
                .ToHashSet(StringComparer.Ordinal);

            // 2. Nếu có ranh giới GeoJSON Polygon trong DB, kiểm tra điểm nằm trong đa giác trước
            string? polygonWardCode = TryMatchGeoJsonPolygon(wards.Select(w => (w.Code, w.BoundaryGeoJson)), latitude, longitude);
            string? polygonLegacyCode = TryMatchGeoJsonPolygon(legacyDistricts.Select(d => (d.Code, d.BoundaryGeoJson)), latitude, longitude);
            if (!string.IsNullOrEmpty(polygonWardCode))
            {
                var mappedLegacySet = mappings
                    .Where(m => string.Equals(m.WardCode, polygonWardCode, StringComparison.OrdinalIgnoreCase))
                    .Select(m => m.LegacyDistrictCode)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var textLegacy = MatchLegacyCodeFromText(legacyDistricts, normOld, normAddr);
                var resolvedLegacy = polygonLegacyCode
                    ?? (!string.IsNullOrEmpty(textLegacy) && (mappedLegacySet.Count == 0 || mappedLegacySet.Contains(textLegacy))
                        ? textLegacy
                        : ResolveUnambiguousLegacyDistrict(polygonWardCode, mappings));

                return new ResolvedJobAdminArea(provinceCode, polygonWardCode, resolvedLegacy, JobAreaResolutionSource.Polygon);
            }

            // 3. Đối chiếu tên Quận/Huyện cũ và Phường/Xã mới từ văn bản địa chỉ (chỉ ghi khi đủ bằng chứng rõ ràng)
            string? legacyCode = MatchLegacyCodeFromText(legacyDistricts, normOld, normAddr);

            // Đối với Phường/Xã mới: ưu tiên cụm có tiền tố "phường / xã / đặc khu";
            // chỉ khớp tên trần sau dấu phẩy khi tên đó KHÔNG trùng tên Quận/Huyện cũ trong cùng tỉnh
            // (tránh nhầm ", Cầu Giấy" hay ", Đống Đa" của địa chỉ cũ thành Phường Cầu Giấy / Phường Đống Đa mới).
            string? wardCode = MatchWardCodeFromText(wards, normAddr, legacyBareNames);

            var resolvedBy = (!string.IsNullOrEmpty(wardCode) || !string.IsNullOrEmpty(legacyCode))
                ? JobAreaResolutionSource.TextMatch
                : JobAreaResolutionSource.Unresolved;

            // 4. Nếu địa chỉ ghi theo kiểu cũ (chưa ra wardCode mới), thử gọi ConvertAdminAddressAsync (old_to_new)
            if (string.IsNullOrEmpty(wardCode) && _locationService is not null && !string.IsNullOrWhiteSpace(address))
            {
                try
                {
                    var converted = await _locationService.ConvertAdminAddressAsync(
                        address,
                        migrateType: "old_to_new",
                        latitude: latitude,
                        longitude: longitude,
                        cancellationToken: cancellationToken);

                    if (converted is not null &&
                        !string.IsNullOrWhiteSpace(converted.ConvertedAddress) &&
                        !string.Equals(converted.ConvertedAddress.Trim(), address.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        var normConverted = Normalize(converted.ConvertedAddress);
                        var convertedWard = MatchWardCodeFromText(wards, normConverted, legacyBareNames);
                        if (!string.IsNullOrEmpty(convertedWard))
                        {
                            wardCode = convertedWard;
                            resolvedBy = JobAreaResolutionSource.ReverseGeocode;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "ConvertAdminAddress fallback skipped while resolving job area.");
                }
            }

            // 5. P1-2: KHÔNG suy đoán mã còn mơ hồ bằng LabelPoint gần nhất, phần tử đầu tiên hay cờ IsPrimary.
            // Chỉ suy luận khi quan hệ ánh xạ trong danh mục là 1-1 tuyệt đối (count == 1).
            if (string.IsNullOrEmpty(wardCode) && !string.IsNullOrEmpty(legacyCode))
            {
                var distinctMappedWards = mappings
                    .Where(m => string.Equals(m.LegacyDistrictCode, legacyCode, StringComparison.OrdinalIgnoreCase))
                    .Select(m => m.WardCode)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (distinctMappedWards.Count == 1)
                {
                    wardCode = distinctMappedWards[0];
                }
            }

            if (string.IsNullOrEmpty(legacyCode) && !string.IsNullOrEmpty(wardCode))
            {
                legacyCode = ResolveUnambiguousLegacyDistrict(wardCode, mappings);
            }

            return new ResolvedJobAdminArea(provinceCode, wardCode, legacyCode, resolvedBy);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to resolve administrative area for ({Lat}, {Lng}). Leaving UNRESOLVED.", latitude, longitude);
            return new ResolvedJobAdminArea(null, null, null, JobAreaResolutionSource.Unresolved);
        }
    }

    private static string? ResolveUnambiguousLegacyDistrict(
        string wardCode,
        IReadOnlyList<Domain.Entities.WardLegacyDistrict> mappings)
    {
        var distinctLegacyCodes = mappings
            .Where(m => string.Equals(m.WardCode, wardCode, StringComparison.OrdinalIgnoreCase))
            .Select(m => m.LegacyDistrictCode)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Nếu phường vắt qua >= 2 quận cũ (vd: Phường Hồng Hà 00097 -> Hoàn Kiếm + Tây Hồ), giữ trống thay vì đoán IsPrimary.
        return distinctLegacyCodes.Count == 1 ? distinctLegacyCodes[0] : null;
    }

    private static string? MatchLegacyCodeFromText(
        IReadOnlyList<Domain.Entities.LegacyDistrict> legacyDistricts,
        string normOld,
        string normAddr)
    {
        var items = legacyDistricts.Select(d => (d.Code, d.Name)).ToList();
        if (!string.IsNullOrEmpty(normOld))
        {
            var fromOld = MatchAreaCodeByName(items, normOld, excludedBareNames: null);
            if (!string.IsNullOrEmpty(fromOld))
                return fromOld;
        }

        return MatchAreaCodeByName(items, normAddr, excludedBareNames: null);
    }

    private static string? MatchWardCodeFromText(
        IReadOnlyList<Domain.Entities.AdminWard> wards,
        string normAddr,
        HashSet<string> collidingLegacyBareNames) =>
        MatchAreaCodeByName(wards.Select(w => (w.Code, w.Name)), normAddr, collidingLegacyBareNames);

    private static string? MatchProvinceCode(
        IReadOnlyList<Domain.Entities.AdminProvince> provinces,
        string normalizedText,
        double lat,
        double lng)
    {
        if (!string.IsNullOrEmpty(normalizedText))
        {
            foreach (var p in provinces.OrderByDescending(x => x.Name.Length))
            {
                var bare = StripAdminPrefix(Normalize(p.Name));
                if (!string.IsNullOrEmpty(bare) && normalizedText.Contains(bare, StringComparison.Ordinal))
                    return p.Code;
            }

            if (normalizedText.Contains("tp hcm", StringComparison.Ordinal) ||
                normalizedText.Contains("tp.hcm", StringComparison.Ordinal) ||
                normalizedText.Contains("tphcm", StringComparison.Ordinal) ||
                normalizedText.Contains("sai gon", StringComparison.Ordinal))
            {
                return provinces.FirstOrDefault(p => p.Code == "79")?.Code;
            }

            if (normalizedText.Contains("ha noi", StringComparison.Ordinal))
            {
                return provinces.FirstOrDefault(p => p.Code == "01")?.Code;
            }
        }

        // Khung tọa độ đại đô thị dự phòng khi chuỗi địa chỉ viết tắt không ghi tên tỉnh
        if (lat is >= 20.55 and <= 21.40 && lng is >= 105.28 and <= 106.05 && provinces.Any(p => p.Code == "01"))
            return "01";
        if (lat is >= 10.35 and <= 11.18 && lng is >= 106.35 and <= 107.05 && provinces.Any(p => p.Code == "79"))
            return "79";
        if (lat is >= 15.90 and <= 16.22 && lng is >= 107.95 and <= 108.35 && provinces.Any(p => p.Code == "48"))
            return "48";

        return null;
    }

    private static string? MatchAreaCodeByName(
        IEnumerable<(string Code, string Name)> items,
        string normalizedAddress,
        HashSet<string>? excludedBareNames = null)
    {
        if (string.IsNullOrEmpty(normalizedAddress))
            return null;

        // Ưu tiên khớp cụm đầy đủ có tiền tố ("phuong dich vong hau", "quan cau giay") trước, rồi mới khớp tên gốc dài nhất
        var materialized = items
            .Select(x => (
                x.Code,
                FullNorm: Normalize(x.Name),
                BareNorm: StripAdminPrefix(Normalize(x.Name))))
            .Where(x => x.BareNorm.Length >= 2)
            .OrderByDescending(x => x.FullNorm.Length)
            .ToList();

        foreach (var item in materialized)
        {
            if (!string.IsNullOrEmpty(item.FullNorm) && normalizedAddress.Contains(item.FullNorm, StringComparison.Ordinal))
                return item.Code;
        }

        // Khớp tên sau dấu phẩy (", cau giay", ", dong da", ", thanh xuan") để không nhầm tên đường ("đường Xuân Thủy" vs phường)
        foreach (var item in materialized.OrderByDescending(x => x.BareNorm.Length))
        {
            if (excludedBareNames is not null && excludedBareNames.Contains(item.BareNorm))
                continue;

            if (normalizedAddress.Contains($", {item.BareNorm}", StringComparison.Ordinal) ||
                normalizedAddress.Contains($",{item.BareNorm}", StringComparison.Ordinal) ||
                normalizedAddress.StartsWith($"{item.BareNorm},", StringComparison.Ordinal))
            {
                return item.Code;
            }
        }

        return null;
    }

    private static string? TryMatchGeoJsonPolygon(
        IEnumerable<(string Code, string? GeoJson)> candidates,
        double lat,
        double lng)
    {
        foreach (var (code, rawJson) in candidates)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
                continue;

            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (GeoJsonContainsPoint(doc.RootElement, lng, lat))
                    return code;
            }
            catch
            {
                // Bỏ qua GeoJSON không hợp lệ
            }
        }

        return null;
    }

    private static bool GeoJsonContainsPoint(JsonElement root, double lng, double lat)
    {
        if (!root.TryGetProperty("type", out var typeProp))
            return false;

        var type = typeProp.GetString();
        if (string.Equals(type, "Polygon", StringComparison.OrdinalIgnoreCase) &&
            root.TryGetProperty("coordinates", out var polyCoords))
        {
            return PolygonRingsContainPoint(polyCoords, lng, lat);
        }

        if (string.Equals(type, "MultiPolygon", StringComparison.OrdinalIgnoreCase) &&
            root.TryGetProperty("coordinates", out var multiCoords))
        {
            foreach (var poly in multiCoords.EnumerateArray())
            {
                if (PolygonRingsContainPoint(poly, lng, lat))
                    return true;
            }
        }

        return false;
    }

    private static bool PolygonRingsContainPoint(JsonElement rings, double lng, double lat)
    {
        var enumerator = rings.EnumerateArray();
        if (!enumerator.MoveNext())
            return false;

        if (!RingContainsPoint(enumerator.Current, lng, lat))
            return false;

        while (enumerator.MoveNext())
        {
            if (RingContainsPoint(enumerator.Current, lng, lat))
                return false;
        }

        return true;
    }

    private static bool RingContainsPoint(JsonElement ring, double x, double y)
    {
        var pts = new List<(double X, double Y)>();
        foreach (var pt in ring.EnumerateArray())
        {
            if (pt.GetArrayLength() >= 2)
                pts.Add((pt[0].GetDouble(), pt[1].GetDouble()));
        }

        var inside = false;
        for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
        {
            var xi = pts[i].X;
            var yi = pts[i].Y;
            var xj = pts[j].X;
            var yj = pts[j].Y;

            var intersect = ((yi > y) != (yj > y)) &&
                            (x < (xj - xi) * (y - yi) / ((yj - yi) == 0 ? 1e-12 : (yj - yi)) + xi);
            if (intersect)
                inside = !inside;
        }

        return inside;
    }

    internal static string StripAdminPrefix(string normalized)
    {
        var s = normalized.Trim();
        foreach (var prefix in AdminPrefixes)
        {
            if (s.StartsWith(prefix, StringComparison.Ordinal))
                return s[prefix.Length..].Trim();
        }
        return s;
    }

    internal static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var decomposed = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var prevSpace = false;

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;

            var c = ch switch
            {
                'đ' or 'Đ' => 'd',
                _ => char.ToLowerInvariant(ch)
            };

            if (char.IsWhiteSpace(c))
            {
                if (!prevSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
            }
            else
            {
                sb.Append(c);
                prevSpace = false;
            }
        }

        return sb.ToString().Trim();
    }
}

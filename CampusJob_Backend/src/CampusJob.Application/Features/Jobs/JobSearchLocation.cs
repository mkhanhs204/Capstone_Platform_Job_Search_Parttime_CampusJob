using System.Globalization;
using System.Text;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Jobs;

public static class JobSearchLocation
{
    private static readonly Dictionary<string, string> MajorProvinceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["01"] = "Hà Nội",
        ["79"] = "Hồ Chí Minh",
        ["48"] = "Đà Nẵng",
        ["31"] = "Hải Phòng",
        ["92"] = "Cần Thơ",
    };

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

    public static string? ResolveProvinceName(string? provinceCode, string? provinceName)
    {
        if (!string.IsNullOrWhiteSpace(provinceName))
            return provinceName.Trim();

        if (!string.IsNullOrWhiteSpace(provinceCode) &&
            MajorProvinceNames.TryGetValue(provinceCode.Trim(), out var mapped))
        {
            return mapped;
        }

        return null;
    }

    public static bool Matches(Job job, JobSearchCriteriaDto criteria)
    {
        var hasProvinceCode = !string.IsNullOrWhiteSpace(criteria.ProvinceCode);
        var hasProvinceName = !string.IsNullOrWhiteSpace(criteria.ProvinceName);
        var hasWardCode = !string.IsNullOrWhiteSpace(criteria.WardCode);
        var hasLegacyDistrictCode = !string.IsNullOrWhiteSpace(criteria.LegacyDistrictCode);
        var hasDistrictName = !string.IsNullOrWhiteSpace(criteria.DistrictName);
        var hasLegacyDistrictName = !string.IsNullOrWhiteSpace(criteria.LegacyDistrictName);

        if (!hasProvinceCode && !hasProvinceName && !hasWardCode && !hasLegacyDistrictCode && !hasDistrictName && !hasLegacyDistrictName)
            return true;

        var normalizedAddress = Normalize(job.Address);

        // 1. Kiểm tra Tỉnh / Thành phố (ưu tiên mã chuẩn trên tin, rơi về văn bản cho tin UNRESOLVED)
        if (hasProvinceCode && !string.IsNullOrWhiteSpace(job.ProvinceCode))
        {
            if (!string.Equals(job.ProvinceCode.Trim(), criteria.ProvinceCode!.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;
        }
        else if (hasProvinceName || hasProvinceCode)
        {
            var resolvedProv = ResolveProvinceName(criteria.ProvinceCode, criteria.ProvinceName);
            if (!string.IsNullOrWhiteSpace(resolvedProv))
            {
                if (string.IsNullOrEmpty(normalizedAddress))
                    return false;

                var prov = StripAdminPrefix(Normalize(resolvedProv));
                if (!MatchesProvince(normalizedAddress, prov))
                    return false;
            }
        }

        // 2. Kiểm tra Phường/Xã mới theo mã (ưu tiên mã chuẩn trên tin; khi WardCode trống chỉ khớp tên có tiền tố phường/xã/đặc khu rõ ràng để tránh nhầm tên quận cũ)
        if (hasWardCode)
        {
            var targetWard = criteria.WardCode!.Trim();
            if (!string.IsNullOrWhiteSpace(job.WardCode))
            {
                return string.Equals(job.WardCode.Trim(), targetWard, StringComparison.OrdinalIgnoreCase);
            }

            if (hasDistrictName)
            {
                if (string.IsNullOrEmpty(normalizedAddress))
                    return false;
                var bareWard = StripAdminPrefix(Normalize(criteria.DistrictName!));
                return MatchesExplicitWard(normalizedAddress, bareWard);
            }

            return false;
        }

        // 3. Kiểm tra Quận/Huyện cũ quen thuộc (khớp trực tiếp legacy_district_code hoặc tập phường mới được ghép từ quận cũ)
        if (hasLegacyDistrictCode)
        {
            var targetLegacy = criteria.LegacyDistrictCode!.Trim();
            if (!string.IsNullOrWhiteSpace(job.LegacyDistrictCode))
            {
                return string.Equals(job.LegacyDistrictCode.Trim(), targetLegacy, StringComparison.OrdinalIgnoreCase);
            }

            if (!string.IsNullOrWhiteSpace(job.WardCode) && criteria.MappedWardCodes is { Count: > 0 })
            {
                return criteria.MappedWardCodes.Contains(job.WardCode.Trim());
            }

            var fallbackLegacyText = criteria.LegacyDistrictName ?? criteria.DistrictName;
            if (!string.IsNullOrWhiteSpace(fallbackLegacyText))
            {
                if (string.IsNullOrEmpty(normalizedAddress))
                    return false;
                var dist = StripAdminPrefix(Normalize(fallbackLegacyText));
                return MatchesDistrict(normalizedAddress, dist);
            }

            return false;
        }

        // 4. Khi chỉ truyền tên khu vực (tương thích ngược)
        var textArea = criteria.DistrictName ?? criteria.LegacyDistrictName;
        if (!string.IsNullOrWhiteSpace(textArea))
        {
            if (string.IsNullOrEmpty(normalizedAddress))
                return false;
            var dist = StripAdminPrefix(Normalize(textArea));
            if (!MatchesDistrict(normalizedAddress, dist))
                return false;
        }

        return true;
    }

    private static bool MatchesProvince(string normalizedAddress, string prov)
    {
        if (string.IsNullOrEmpty(prov)) return true;
        if (normalizedAddress.Contains(prov, StringComparison.Ordinal)) return true;

        if (prov == "ho chi minh")
        {
            return normalizedAddress.Contains("tp hcm", StringComparison.Ordinal)
                || normalizedAddress.Contains("tp.hcm", StringComparison.Ordinal)
                || normalizedAddress.Contains("tphcm", StringComparison.Ordinal)
                || normalizedAddress.Contains("sai gon", StringComparison.Ordinal);
        }

        return false;
    }

    private static bool MatchesExplicitWard(string normalizedAddress, string bareWard)
    {
        if (string.IsNullOrEmpty(bareWard)) return false;
        return normalizedAddress.Contains($"phuong {bareWard}", StringComparison.Ordinal)
            || normalizedAddress.Contains($"xa {bareWard}", StringComparison.Ordinal)
            || normalizedAddress.Contains($"dac khu {bareWard}", StringComparison.Ordinal)
            || normalizedAddress.Contains($"p. {bareWard}", StringComparison.Ordinal)
            || normalizedAddress.Contains($"p.{bareWard}", StringComparison.Ordinal);
    }

    private static bool MatchesDistrict(string normalizedAddress, string dist)
    {
        if (string.IsNullOrEmpty(dist)) return true;
        if (normalizedAddress.Contains(dist, StringComparison.Ordinal)) return true;

        if (dist.Contains('-') || dist.Contains('/'))
        {
            var parts = dist.Split(['-', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts)
            {
                if (part.Length >= 3 && normalizedAddress.Contains(part, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    private static string StripAdminPrefix(string value)
    {
        var s = value.Trim();
        foreach (var prefix in AdminPrefixes)
        {
            if (s.StartsWith(prefix, StringComparison.Ordinal))
                return s[prefix.Length..].Trim();
        }
        return s;
    }

    private static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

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

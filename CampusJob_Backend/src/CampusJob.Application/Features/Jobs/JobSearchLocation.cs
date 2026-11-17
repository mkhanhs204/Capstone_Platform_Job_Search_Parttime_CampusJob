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
        var hasProvince = !string.IsNullOrWhiteSpace(criteria.ProvinceName);
        var hasDistrict = !string.IsNullOrWhiteSpace(criteria.DistrictName);
        if (!hasProvince && !hasDistrict) return true;

        var normalizedAddress = Normalize(job.Address);
        if (string.IsNullOrEmpty(normalizedAddress)) return false;

        if (hasProvince)
        {
            var prov = StripAdminPrefix(Normalize(criteria.ProvinceName!));
            if (!MatchesProvince(normalizedAddress, prov))
                return false;
        }

        if (hasDistrict)
        {
            var dist = StripAdminPrefix(Normalize(criteria.DistrictName!));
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

    private static bool MatchesDistrict(string normalizedAddress, string dist)
    {
        if (string.IsNullOrEmpty(dist)) return true;
        if (normalizedAddress.Contains(dist, StringComparison.Ordinal)) return true;

        // Handle merged administrative names like "van mieu - quoc tu giam"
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

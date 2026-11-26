using System.Globalization;
using System.Text;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobDiscovery.DTOs;

namespace CampusJob.Application.Features.JobDiscovery.Queries.GetReferenceAreas;

public sealed class GetReferenceAreasHandler
{
    private readonly IJobDiscoveryReadRepository _discoveryRepository;

    public GetReferenceAreasHandler(IJobDiscoveryReadRepository discoveryRepository)
    {
        _discoveryRepository = discoveryRepository;
    }

    public async Task<Result<GetReferenceAreasResponse>> HandleAsync(
        GetReferenceAreasQuery query,
        CancellationToken cancellationToken = default)
    {
        query ??= new GetReferenceAreasQuery();
        var provCode = string.IsNullOrWhiteSpace(query.ProvinceCode) || query.ProvinceCode == "all"
            ? null
            : query.ProvinceCode.Trim();

        var snapshot = await _discoveryRepository.GetAdminCatalogSnapshotAsync(provCode, cancellationToken);
        var kwNorm = Normalize(query.Keyword);

        var wardByCode = snapshot.Wards.ToDictionary(w => w.Code, StringComparer.OrdinalIgnoreCase);
        var legacyByCode = snapshot.LegacyDistricts.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);

        var legacyNamesByWard = snapshot.WardLegacyDistricts
            .GroupBy(m => m.WardCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g
                    .OrderByDescending(x => x.IsPrimary)
                    .Select(x => legacyByCode.TryGetValue(x.LegacyDistrictCode, out var d) ? d.Name : null)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Cast<string>()
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);

        var wardNamesByLegacy = snapshot.WardLegacyDistricts
            .GroupBy(m => m.LegacyDistrictCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g
                    .OrderByDescending(x => x.IsPrimary)
                    .Select(x => wardByCode.TryGetValue(x.WardCode, out var w) ? w.Name : null)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Cast<string>()
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);

        var campuses = snapshot.Campuses
            .Where(c => string.IsNullOrEmpty(kwNorm) ||
                        Normalize($"{c.ShortLabel} {c.UniversityName} {c.CampusName} {c.Address}").Contains(kwNorm, StringComparison.Ordinal))
            .Select(c => new CampusReferenceDto(
                Id: c.Id,
                Code: c.Code,
                UniversityName: c.UniversityName,
                CampusName: c.CampusName,
                ShortLabel: c.ShortLabel,
                Address: c.Address,
                ProvinceCode: c.ProvinceCode,
                WardCode: c.WardCode,
                LegacyDistrictCode: c.LegacyDistrictCode,
                Latitude: c.Location.Y,
                Longitude: c.Location.X))
            .ToArray();

        var wards = snapshot.Wards
            .Select(w =>
            {
                legacyNamesByWard.TryGetValue(w.Code, out var legNames);
                return new WardReferenceDto(
                    Code: w.Code,
                    Name: w.Name,
                    ProvinceCode: w.ProvinceCode,
                    LegacyDistrictNames: legNames ?? []);
            })
            .Where(w => string.IsNullOrEmpty(kwNorm) ||
                        Normalize($"{w.Name} {string.Join(" ", w.LegacyDistrictNames)}").Contains(kwNorm, StringComparison.Ordinal))
            .Take(string.IsNullOrEmpty(kwNorm) ? 60 : 25)
            .ToArray();

        var legacyDistricts = snapshot.LegacyDistricts
            .Select(d =>
            {
                wardNamesByLegacy.TryGetValue(d.Code, out var mappedNames);
                var names = mappedNames ?? [];
                return new LegacyDistrictReferenceDto(
                    Code: d.Code,
                    Name: d.Name,
                    ProvinceCode: d.ProvinceCode,
                    MappedWardCount: names.Count,
                    MappedWardNames: names);
            })
            .Where(d => string.IsNullOrEmpty(kwNorm) ||
                        Normalize($"{d.Name} {string.Join(" ", d.MappedWardNames)}").Contains(kwNorm, StringComparison.Ordinal))
            .Take(25)
            .ToArray();

        return Result<GetReferenceAreasResponse>.Success(new GetReferenceAreasResponse(
            Campuses: campuses,
            Wards: wards,
            LegacyDistricts: legacyDistricts));
    }

    private static string Normalize(string? input)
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

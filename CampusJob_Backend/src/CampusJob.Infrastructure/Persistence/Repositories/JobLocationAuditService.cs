using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class JobLocationAuditService : IJobLocationAuditService
{
    private readonly CampusJobDbContext _dbContext;
    private readonly IAdminAreaResolver _areaResolver;

    public JobLocationAuditService(
        CampusJobDbContext dbContext,
        IAdminAreaResolver areaResolver)
    {
        _dbContext = dbContext;
        _areaResolver = areaResolver;
    }

    public async Task<JobLocationAuditReportDto> AuditAndClassifyAsync(
        bool applyChanges = false,
        CancellationToken cancellationToken = default)
    {
        var jobs = applyChanges
            ? await _dbContext.Jobs.OrderBy(j => j.Id).ToListAsync(cancellationToken)
            : await _dbContext.Jobs.AsNoTracking().OrderBy(j => j.Id).ToListAsync(cancellationToken);

        var items = new List<JobLocationAuditItemDto>(jobs.Count);
        var preservedConfirmed = 0;
        var preservedGeocoded = 0;
        var legacyUnverified = 0;
        var fallbackCount = 0;
        var areaResolved = 0;
        var areaUnresolved = 0;
        var updatedRows = 0;

        foreach (var job in jobs)
        {
            var lat = job.Location?.Y ?? 0;
            var lng = job.Location?.X ?? 0;
            var currentSource = job.LocationSource;
            JobLocationSource proposedSource;
            string note;

            if (job.IsRemote)
            {
                proposedSource = JobLocationSource.FallbackCoordinate;
                fallbackCount++;
                note = "Tin làm việc từ xa (Online) -> không ghim lên bản đồ.";
            }
            else if (job.Location is null ||
                     (Math.Abs(lat) < 1e-6 && Math.Abs(lng) < 1e-6) ||
                     lat is < -90 or > 90 ||
                     lng is < -180 or > 180 ||
                     JobDiscoveryLocationRules.IsKnownFallbackForAddress(lat, lng, job.Address))
            {
                proposedSource = JobLocationSource.FallbackCoordinate;
                fallbackCount++;
                note = "Tọa độ (0,0) hoặc tọa độ dự phòng cố định không khớp địa chỉ -> cấm ghim.";
            }
            else if (currentSource == JobLocationSource.RecruiterConfirmedPin)
            {
                proposedSource = JobLocationSource.RecruiterConfirmedPin;
                preservedConfirmed++;
                note = "Giữ nguyên ghim đã được Nhà tuyển dụng xác thực trực tiếp.";
            }
            else if (currentSource == JobLocationSource.GeocodedAddress)
            {
                proposedSource = JobLocationSource.GeocodedAddress;
                preservedGeocoded++;
                note = "Giữ nguyên tọa độ geocode thực tế.";
            }
            else
            {
                // Quy tắc kiểm toán trung thực Mốc 2: bản ghi lịch sử chưa có bằng chứng xác thực ghim giữ nguyên LEGACY_UNVERIFIED
                proposedSource = JobLocationSource.LegacyUnverified;
                legacyUnverified++;
                note = "Dữ liệu lịch sử khớp khu vực nhưng chưa xác thực ghim cơ sở -> giữ trung thực LEGACY_UNVERIFIED.";
            }

            string? nextProv = job.ProvinceCode;
            string? nextWard = job.WardCode;
            string? nextLegacyDist = job.LegacyDistrictCode;
            var nextResolvedBy = job.AreaResolvedBy;

            if (job.IsRemote || proposedSource == JobLocationSource.FallbackCoordinate)
            {
                nextProv = null;
                nextWard = null;
                nextLegacyDist = null;
                nextResolvedBy = JobAreaResolutionSource.Unresolved;
            }
            else
            {
                // Chỉ bảo toàn mã có nguồn chứng cứ mạnh (Polygon hoặc ReverseGeocode đã xác nhận).
                // Với tin UNRESOLVED hoặc TEXT_MATCH lịch sử, cho resolver chạy lại để loại bỏ mã suy đoán cũ.
                if (nextResolvedBy is not (JobAreaResolutionSource.Polygon or JobAreaResolutionSource.ReverseGeocode) ||
                    string.IsNullOrEmpty(nextProv))
                {
                    var resolved = await _areaResolver.ResolveJobAreaAsync(lat, lng, job.Address, null, cancellationToken);
                    nextProv = resolved.ProvinceCode;
                    nextWard = resolved.WardCode;
                    nextLegacyDist = resolved.LegacyDistrictCode;
                    nextResolvedBy = resolved.ResolvedBy;
                }

                if (!string.IsNullOrEmpty(nextWard) || !string.IsNullOrEmpty(nextLegacyDist) || !string.IsNullOrEmpty(nextProv))
                    areaResolved++;
                else
                    areaUnresolved++;
            }

            var changed =
                job.LocationSource != proposedSource ||
                job.ProvinceCode != nextProv ||
                job.WardCode != nextWard ||
                job.LegacyDistrictCode != nextLegacyDist ||
                job.AreaResolvedBy != nextResolvedBy;

            if (changed)
            {
                updatedRows++;
                if (applyChanges)
                {
                    job.LocationSource = proposedSource;
                    job.ProvinceCode = nextProv;
                    job.WardCode = nextWard;
                    job.LegacyDistrictCode = nextLegacyDist;
                    job.AreaResolvedBy = nextResolvedBy;
                }
            }

            items.Add(new JobLocationAuditItemDto(
                JobId: job.Id,
                Title: job.Title,
                Address: job.Address,
                Latitude: lat,
                Longitude: lng,
                IsRemote: job.IsRemote,
                CurrentLocationSource: currentSource,
                ProposedLocationSource: proposedSource,
                ProposedProvinceCode: nextProv,
                ProposedWardCode: nextWard,
                ProposedLegacyDistrictCode: nextLegacyDist,
                ProposedAreaResolvedBy: nextResolvedBy,
                AuditNote: note));
        }

        if (applyChanges && updatedRows > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new JobLocationAuditReportDto(
            DryRun: !applyChanges,
            TotalJobsScanned: jobs.Count,
            PreservedConfirmedPinCount: preservedConfirmed,
            PreservedGeocodedCount: preservedGeocoded,
            ClassifiedLegacyUnverifiedCount: legacyUnverified,
            ClassifiedFallbackCount: fallbackCount,
            AreaResolvedCount: areaResolved,
            AreaUnresolvedCount: areaUnresolved,
            UpdatedRowCount: updatedRows,
            Items: items);
    }
}

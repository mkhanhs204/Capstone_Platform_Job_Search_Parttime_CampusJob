using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class JobDiscoveryReadRepository : IJobDiscoveryReadRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobDiscoveryReadRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
        JobDiscoveryRepositoryQuery query,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var criteria = query.Criteria ?? new JobSearchCriteriaDto();

        var baseOnsiteQuery = BuildCommonPublicQuery(criteria, nowUtc)
            .Where(j => !j.IsRemote && j.LocationSource != JobLocationSource.FallbackCoordinate);

        if (query.OnsiteViewport is { } vp)
        {
            if (_dbContext.Database.IsRelational())
            {
                // Mở nhẹ 0.0002 độ (~22m) ở tầng SQL để không làm rơi điểm sát biên trước khi lọc chính xác ở Application
                var geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
                var envelope = new Envelope(
                    Math.Max(-180.0, vp.MinLng - 0.0002),
                    Math.Min(180.0, vp.MaxLng + 0.0002),
                    Math.Max(-90.0, vp.MinLat - 0.0002),
                    Math.Min(90.0, vp.MaxLat + 0.0002));
                var bbox = geometryFactory.ToGeometry(envelope);
                baseOnsiteQuery = baseOnsiteQuery.Where(j => bbox.Contains(j.Location));
            }
            else
            {
                baseOnsiteQuery = baseOnsiteQuery.Where(j =>
                    j.Location != null &&
                    j.Location.Y >= vp.MinLat &&
                    j.Location.Y <= vp.MaxLat &&
                    j.Location.X >= vp.MinLng &&
                    j.Location.X <= vp.MaxLng);
            }
        }
        else if (!string.IsNullOrWhiteSpace(criteria.ProvinceCode))
        {
            var pCode = criteria.ProvinceCode.Trim();
            baseOnsiteQuery = baseOnsiteQuery.Where(j => j.ProvinceCode == null || j.ProvinceCode == pCode);
        }

        var onsiteIds = await baseOnsiteQuery
            .Select(j => j.Id)
            .ToArrayAsync(cancellationToken);

        var onsiteJobs = onsiteIds.Length == 0
            ? Array.Empty<Job>()
            : (IReadOnlyList<Job>)await AttachGraph(_dbContext.Jobs.AsNoTracking().Where(j => onsiteIds.Contains(j.Id)))
                .AsSplitQuery()
                .ToListAsync(cancellationToken);

        var remoteIds = await BuildCommonPublicQuery(criteria, nowUtc)
            .Where(j => j.IsRemote)
            .Select(j => j.Id)
            .ToArrayAsync(cancellationToken);

        var remoteJobs = remoteIds.Length == 0
            ? Array.Empty<Job>()
            : (IReadOnlyList<Job>)await AttachGraph(_dbContext.Jobs.AsNoTracking().Where(j => remoteIds.Contains(j.Id)))
                .AsSplitQuery()
                .ToListAsync(cancellationToken);

        return new JobDiscoveryQueryCandidates(onsiteJobs, remoteJobs);
    }

    public async Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        var ids = await _dbContext.SavedJobs
            .AsNoTracking()
            .Where(s => s.JobSeekerId == jobSeekerId)
            .Select(s => s.JobId)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    public async Task<AdminCatalogSnapshot> GetAdminCatalogSnapshotAsync(
        string? provinceCode = null,
        CancellationToken cancellationToken = default)
    {
        var normProv = string.IsNullOrWhiteSpace(provinceCode) ? null : provinceCode.Trim();

        var provinces = await _dbContext.AdminProvinces
            .AsNoTracking()
            .OrderByDescending(p => p.IsMajor)
            .ThenBy(p => p.Code)
            .ToListAsync(cancellationToken);

        var wardsQuery = _dbContext.AdminWards.AsNoTracking();
        var legacyQuery = _dbContext.LegacyDistricts.AsNoTracking();
        var campusesQuery = _dbContext.Campuses.AsNoTracking().Where(c => c.IsActive);

        if (!string.IsNullOrEmpty(normProv))
        {
            wardsQuery = wardsQuery.Where(w => w.ProvinceCode == normProv);
            legacyQuery = legacyQuery.Where(d => d.ProvinceCode == normProv);
            campusesQuery = campusesQuery.Where(c => c.ProvinceCode == normProv);
        }

        var wards = await wardsQuery.OrderBy(w => w.Code).ToListAsync(cancellationToken);
        var legacyDistricts = await legacyQuery.OrderBy(d => d.Code).ToListAsync(cancellationToken);
        var campuses = await campusesQuery.OrderBy(c => c.Id).ToListAsync(cancellationToken);

        var wardCodes = wards.Select(w => w.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mappings = wardCodes.Count == 0
            ? new List<WardLegacyDistrict>()
            : await _dbContext.WardLegacyDistricts
                .AsNoTracking()
                .Where(m => wardCodes.Contains(m.WardCode))
                .ToListAsync(cancellationToken);

        return new AdminCatalogSnapshot(provinces, wards, legacyDistricts, mappings, campuses);
    }

    public async Task<IReadOnlyList<Job>> GetJobsByIdsForJourneyAsync(
        IReadOnlyList<long> jobIds,
        CancellationToken cancellationToken = default)
    {
        if (jobIds is null || jobIds.Count == 0)
            return Array.Empty<Job>();

        var distinctIds = jobIds.Where(id => id > 0).Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Array.Empty<Job>();

        return await AttachGraph(
                _dbContext.Jobs
                    .AsNoTracking()
                    .Where(j => distinctIds.Contains(j.Id) && j.Status == JobStatus.Open && !j.IsHidden)
                    .Where(JobPublicationRules.ModerationApproved))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
    }

    public async Task<Job?> GetJobForApplicantJourneyAsync(long jobId, CancellationToken cancellationToken = default) =>
        await AttachGraph(
                _dbContext.Jobs
                    .AsNoTracking()
                    .Where(j => j.Id == jobId
                             && j.AiModerationStatus != JobAiModerationStatus.Rejected
                             && j.ManagerModerationStatus != JobManagerModerationStatus.Rejected))
            .AsSplitQuery()
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<Job> BuildCommonPublicQuery(JobSearchCriteriaDto criteria, DateTime nowUtc)
    {
        var jobsQuery = _dbContext.Jobs
            .AsNoTracking()
            .Where(j => j.Status == JobStatus.Open
                     && !j.IsHidden
                     && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > nowUtc))
            .Where(JobPublicationRules.ModerationApproved);

        if (!string.IsNullOrWhiteSpace(criteria.Keyword))
        {
            var kw = criteria.Keyword.Trim().ToLower();
            jobsQuery = jobsQuery.Where(j =>
                j.Title.ToLower().Contains(kw) ||
                j.Description.ToLower().Contains(kw) ||
                j.Address.ToLower().Contains(kw) ||
                j.Recruiter.CompanyName.ToLower().Contains(kw));
        }

        if (criteria.CategoryIds is { Count: > 0 })
        {
            jobsQuery = jobsQuery.Where(j => criteria.CategoryIds.Contains(j.CategoryId));
        }
        else if (criteria.CategoryId is > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.CategoryId == criteria.CategoryId.Value);
        }

        if (JobSearchSalary.HasSalaryFilter(criteria))
        {
            jobsQuery = jobsQuery.Where(j => j.Salary.HasValue && j.Salary.Value > 0);
        }

        if (criteria.SalaryType.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.SalaryType == criteria.SalaryType.Value);
        }

        if (criteria.Urgent.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.Urgent == criteria.Urgent.Value);
        }

        if (criteria.JobType.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.JobType == criteria.JobType.Value);
        }

        return jobsQuery;
    }

    private static IQueryable<Job> AttachGraph(IQueryable<Job> query) =>
        query
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.RecurringShifts)
                .ThenInclude(r => r.Applications)
            .Include(j => j.Applications)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications);
}

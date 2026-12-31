using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public sealed record JobDiscoveryRepositoryQuery(
    JobSearchCriteriaDto Criteria,
    ViewportBoundsDto? OnsiteViewport);

public sealed record JobDiscoveryQueryCandidates(
    IReadOnlyList<Job> OnsiteJobs,
    IReadOnlyList<Job> RemoteJobs);

public sealed record AdminCatalogSnapshot(
    IReadOnlyList<AdminProvince> Provinces,
    IReadOnlyList<AdminWard> Wards,
    IReadOnlyList<LegacyDistrict> LegacyDistricts,
    IReadOnlyList<WardLegacyDistrict> WardLegacyDistricts,
    IReadOnlyList<Campus> Campuses)
{
    public static readonly AdminCatalogSnapshot Empty = new([], [], [], [], []);
}

public interface IJobDiscoveryReadRepository
{
    Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
        JobDiscoveryRepositoryQuery query,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<AdminCatalogSnapshot> GetAdminCatalogSnapshotAsync(
        string? provinceCode = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(AdminCatalogSnapshot.Empty);

    Task<IReadOnlyList<Job>> GetJobsByIdsForJourneyAsync(
        IReadOnlyList<long> jobIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Job>>([]);

    /// <summary>
    /// Một tin dù đã đóng, hết hạn hay bị ẩn (trừ tin bị từ chối kiểm duyệt).
    /// Chỉ gọi sau khi đã xác nhận người gọi có đơn còn hiệu lực ở tin đó.
    /// </summary>
    Task<Job?> GetJobForApplicantJourneyAsync(long jobId, CancellationToken cancellationToken = default) =>
        Task.FromResult<Job?>(null);
}

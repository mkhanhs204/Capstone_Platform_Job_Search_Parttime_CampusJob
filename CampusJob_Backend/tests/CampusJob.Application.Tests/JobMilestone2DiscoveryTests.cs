using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.JobDiscovery.Queries.GetAreaCounts;
using CampusJob.Application.Features.JobDiscovery.Queries.GetReferenceAreas;
using CampusJob.Application.Features.JobDiscovery.Queries.SearchJobDiscovery;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetJobsList;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Application.Tests;

public sealed class JobMilestone2DiscoveryTests
{
    private static readonly GeometryFactory Geo = new(new PrecisionModel(), 4326);
    private static readonly DateTime FixedNowUtc = new(2026, 11, 24, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Tomorrow = new(2026, 11, 25);

    [Fact]
    public async Task RadiusBoundary_2999_3000_3001_3004_ShouldIncludeOnly2999And3000InPointsGridAndListModes()
    {
        const double centerLat = 21.0368;
        const double centerLng = 105.7832;
        var origin = new GeoLocation(centerLat, centerLng);

        static double OffsetLatForExactKm(double baseLat, double km) =>
            baseLat + (km / 6371.0) * (180.0 / Math.PI);

        var recruiter = new Recruiter { Id = "rec-rad", CompanyName = "Campus Cafe", IsVerified = true };
        var category = new Category { Id = 1, Name = "F&B" };

        var job2999 = CreateShiftJob(1, "Quán cách 2.999 km", OffsetLatForExactKm(centerLat, 2.999), centerLng, recruiter, category, vacancies: 2);
        var job3000 = CreateShiftJob(2, "Quán đúng biên 3.000 km", OffsetLatForExactKm(centerLat, 3.000), centerLng, recruiter, category, vacancies: 3);
        var job3001 = CreateShiftJob(3, "Quán ngoài biên 3.001 km", OffsetLatForExactKm(centerLat, 3.001), centerLng, recruiter, category, vacancies: 4);
        var job3004 = CreateShiftJob(4, "Quán 3.004 km (nếu làm tròn sớm sẽ thành 3.00)", OffsetLatForExactKm(centerLat, 3.004), centerLng, recruiter, category, vacancies: 5);

        Assert.InRange(origin.CalculateDistanceKm(new GeoLocation(job2999.Location.Y, job2999.Location.X)), 2.998999, 2.999001);
        Assert.InRange(origin.CalculateDistanceKm(new GeoLocation(job3000.Location.Y, job3000.Location.X)), 2.999999, 3.000001);
        Assert.InRange(origin.CalculateDistanceKm(new GeoLocation(job3001.Location.Y, job3001.Location.X)), 3.000999, 3.001001);
        Assert.InRange(origin.CalculateDistanceKm(new GeoLocation(job3004.Location.Y, job3004.Location.X)), 3.003999, 3.004001);

        var allJobs = new[] { job2999, job3000, job3001, job3004 };
        var discoveryRepo = new StubCatalogDiscoveryRepo(allJobs, [], AdminCatalogSnapshot.Empty);
        var searchHandler = new SearchJobDiscoveryHandler(discoveryRepo, new AnonUser(), new FixedClock(FixedNowUtc));
        var radiusCenter = new RadiusCenterDto(centerLat, centerLng, 3.0, "ĐHQGHN - Cổng Xuân Thủy", "campus");

        // 1. Chế độ points
        var pointsRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: radiusCenter,
            SortBy: "distance"))).Value!;

        Assert.Equal("points", pointsRes.Mode);
        Assert.Equal(2, pointsRes.Totals.JobCount);
        Assert.Equal(5, pointsRes.Totals.OpenVacancies);
        Assert.NotNull(pointsRes.Locations);
        Assert.Equal(pointsRes.Totals.JobCount, pointsRes.Locations!.Sum(l => l.JobCount));
        Assert.Equal([1L, 2L], pointsRes.ListPage.Items.Select(i => i.Id).ToArray());

        // 2. Chế độ ép grid (ForceGridMode = true) trên CÙNG tập dữ liệu
        var gridRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: radiusCenter,
            Zoom: 12.0,
            ForceGridMode: true))).Value!;

        Assert.Equal("grid", gridRes.Mode);
        Assert.Equal(pointsRes.Totals.JobCount, gridRes.Totals.JobCount);
        Assert.Equal(pointsRes.Totals.OpenVacancies, gridRes.Totals.OpenVacancies);
        Assert.NotNull(gridRes.Grid);
        Assert.NotEmpty(gridRes.Grid!);
        Assert.Equal(gridRes.Totals.JobCount, gridRes.Grid!.Sum(g => g.JobCount));
        Assert.Equal(gridRes.Totals.OpenVacancies, gridRes.Grid!.Sum(g => g.OpenVacancies));

        // 3. Đối chiếu đồng bộ với GetJobsListHandler
        var listHandler = new GetJobsListHandler(new StubJobListRepo(allJobs), new AnonUser(), new FixedClock(FixedNowUtc));
        var listRes = (await listHandler.HandleAsync(new GetJobsListQuery(
            Latitude: centerLat,
            Longitude: centerLng,
            RadiusKm: 3.0))).Value!;

        Assert.Equal(2, listRes.TotalCount);
        Assert.Equal([1L, 2L], listRes.Items.Select(i => i.Id).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task LocationSourceRules_ShouldRejectFallbackCoordinateEvenWithValidLatLng_AndSurfaceVerifiedPin()
    {
        var recruiter = new Recruiter { Id = "rec-src", CompanyName = "Phúc Long", IsVerified = true };
        var category = new Category { Id = 1, Name = "F&B" };

        var confirmedJob = CreateShiftJob(10, "Tin đã ghim bản đồ", 21.0185, 105.8272, recruiter, category, vacancies: 2);
        confirmedJob.LocationSource = JobLocationSource.RecruiterConfirmedPin;

        var legacyJob = CreateShiftJob(11, "Tin lịch sử chưa xác thực ghim", 21.0255, 105.8150, recruiter, category, vacancies: 1);
        legacyJob.LocationSource = JobLocationSource.LegacyUnverified;

        var fallbackJob = CreateShiftJob(12, "Tin bị gắn FallbackCoordinate", 21.0310, 105.7950, recruiter, category, vacancies: 4);
        fallbackJob.LocationSource = JobLocationSource.FallbackCoordinate;

        var repo = new StubCatalogDiscoveryRepo([confirmedJob, legacyJob, fallbackJob], [], AdminCatalogSnapshot.Empty);
        var handler = new SearchJobDiscoveryHandler(repo, new AnonUser(), new FixedClock(FixedNowUtc));

        var res = (await handler.HandleAsync(new SearchJobDiscoveryRequest(GeoMode: JobDiscoveryGeoMode.AdminArea))).Value!;

        Assert.Equal(2, res.Totals.JobCount);
        Assert.DoesNotContain(res.ListPage.Items, i => i.Id == 12);

        var confirmedPin = Assert.Single(res.Locations!, l => l.LocationKey == "21.0185:105.8272");
        Assert.True(confirmedPin.HasVerifiedPin);
        Assert.Equal(JobLocationSource.RecruiterConfirmedPin, confirmedPin.PrimaryLocationSource);

        var legacyPin = Assert.Single(res.Locations!, l => l.LocationKey == "21.0255:105.8150");
        Assert.False(legacyPin.HasVerifiedPin);
        Assert.Equal(JobLocationSource.LegacyUnverified, legacyPin.PrimaryLocationSource);
    }

    [Fact]
    public async Task DualAdministrativeSearch_NewWardVsLegacyDistrict_AreaCounts_AndReferenceAreas_ShouldMatchAccurately()
    {
        var recruiter = new Recruiter { Id = "rec-adm", CompanyName = "Highlands", IsVerified = true };
        var category = new Category { Id = 1, Name = "F&B" };

        // Job 21: Phường Ngọc Hà mới (trước thuộc Quận Ba Đình cũ) — địa chỉ gõ ngắn "12 Đội Cấn" không có chữ "Ngọc Hà"
        var jobNgocHa = CreateShiftJob(21, "Barista Đội Cấn", 21.0340, 105.8210, recruiter, category, vacancies: 2, address: "Số 12 Đội Cấn");
        jobNgocHa.ProvinceCode = "01";
        jobNgocHa.WardCode = "00008";
        jobNgocHa.LegacyDistrictCode = "001";
        jobNgocHa.AreaResolvedBy = JobAreaResolutionSource.ReverseGeocode;

        // Job 22: Phường Cầu Giấy mới (thuộc Quận Cầu Giấy cũ)
        var jobCauGiay = CreateShiftJob(22, "Thu ngân Xuân Thủy", 21.0368, 105.7832, recruiter, category, vacancies: 3, address: "241 Xuân Thủy");
        jobCauGiay.ProvinceCode = "01";
        jobCauGiay.WardCode = "00166";
        jobCauGiay.LegacyDistrictCode = "005";

        // Job 23: Phường Nghĩa Đô mới (cũng thuộc Quận Cầu Giấy cũ!)
        var jobNghiaDo = CreateShiftJob(23, "Phục vụ Hoàng Quốc Việt", 21.0462, 105.7920, recruiter, category, vacancies: 4, address: "106 Hoàng Quốc Việt");
        jobNghiaDo.ProvinceCode = "01";
        jobNghiaDo.WardCode = "00160";
        jobNghiaDo.LegacyDistrictCode = "005";

        var catalog = new AdminCatalogSnapshot(
            Provinces: [new AdminProvince { Code = "01", Name = "Thành phố Hà Nội", IsMajor = true }],
            Wards:
            [
                new AdminWard { Code = "00008", ProvinceCode = "01", Name = "Phường Ngọc Hà" },
                new AdminWard { Code = "00160", ProvinceCode = "01", Name = "Phường Nghĩa Đô" },
                new AdminWard { Code = "00166", ProvinceCode = "01", Name = "Phường Cầu Giấy" }
            ],
            LegacyDistricts:
            [
                new LegacyDistrict { Code = "001", ProvinceCode = "01", Name = "Quận Ba Đình" },
                new LegacyDistrict { Code = "005", ProvinceCode = "01", Name = "Quận Cầu Giấy" }
            ],
            WardLegacyDistricts:
            [
                new WardLegacyDistrict { WardCode = "00008", LegacyDistrictCode = "001", IsPrimary = true },
                new WardLegacyDistrict { WardCode = "00160", LegacyDistrictCode = "005", IsPrimary = true },
                new WardLegacyDistrict { WardCode = "00166", LegacyDistrictCode = "005", IsPrimary = true }
            ],
            Campuses:
            [
                new Campus
                {
                    Id = 1,
                    Code = "vnu-xt",
                    UniversityName = "ĐHQG Hà Nội",
                    CampusName = "Cổng 144 Xuân Thủy",
                    ShortLabel = "ĐHQGHN - Cổng Xuân Thủy",
                    Address = "144 Xuân Thủy, Cầu Giấy, Hà Nội",
                    ProvinceCode = "01",
                    WardCode = "00166",
                    LegacyDistrictCode = "005",
                    Location = Geo.CreatePoint(new Coordinate(105.7845, 21.0375)),
                    IsActive = true
                }
            ]);

        var repo = new StubCatalogDiscoveryRepo([jobNgocHa, jobCauGiay, jobNghiaDo], [], catalog);
        var searchHandler = new SearchJobDiscoveryHandler(repo, new AnonUser(), new FixedClock(FixedNowUtc));
        var areaCountsHandler = new GetAreaCountsHandler(repo, new FixedClock(FixedNowUtc));
        var refHandler = new GetReferenceAreasHandler(repo);

        // 1. Lọc theo mã Phường Ngọc Hà mới (00008) -> khớp chính xác Job 21 dù chuỗi địa chỉ không ghi "Ngọc Hà"
        var ngocHaRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: new JobDiscoveryFilterDto(ProvinceCode: "01", WardCode: "00008")))).Value!;
        Assert.Equal(1, ngocHaRes.Totals.JobCount);
        Assert.Equal(21L, Assert.Single(ngocHaRes.ListPage.Items).Id);

        // 2. Lọc theo mã Phường Cầu Giấy mới (00166) -> chỉ trả Job 22 (1 tin)
        var wardCgRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: new JobDiscoveryFilterDto(ProvinceCode: "01", WardCode: "00166")))).Value!;
        Assert.Equal(1, wardCgRes.Totals.JobCount);
        Assert.Equal(22L, Assert.Single(wardCgRes.ListPage.Items).Id);

        // 3. Lọc theo Quận Cầu Giấy cũ quen thuộc (005) -> trả đủ cả Job 22 (P. Cầu Giấy) + Job 23 (P. Nghĩa Đô) = 2 tin, 7 chỗ trống!
        var legacyCgRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: new JobDiscoveryFilterDto(ProvinceCode: "01", LegacyDistrictCode: "005")))).Value!;
        Assert.Equal(2, legacyCgRes.Totals.JobCount);
        Assert.Equal(7, legacyCgRes.Totals.OpenVacancies);

        // 4. Đếm theo khu vực (area-counts) ở cả 2 cấp ward và legacyDistrict
        var wardCounts = (await areaCountsHandler.HandleAsync(new GetAreaCountsQuery("01", "ward"))).Value!;
        Assert.Equal(3, wardCounts.Items.Count);
        Assert.Equal(3, wardCounts.Items.Sum(x => x.JobCount));

        var legacyCounts = (await areaCountsHandler.HandleAsync(new GetAreaCountsQuery("01", "legacyDistrict"))).Value!;
        Assert.Equal(2, legacyCounts.Items.Count);
        var cgCountItem = Assert.Single(legacyCounts.Items, x => x.Code == "005");
        Assert.Equal(2, cgCountItem.JobCount);
        Assert.Equal(7, cgCountItem.OpenVacancies);

        // 5. Gợi ý song song (reference-areas) với từ khóa "Cầu Giấy"
        var refs = (await refHandler.HandleAsync(new GetReferenceAreasQuery("01", "Cầu Giấy"))).Value!;
        Assert.Single(refs.Campuses);
        Assert.Contains(refs.Wards, w => w.Code == "00166");
        var legacyRef = Assert.Single(refs.LegacyDistricts, d => d.Code == "005");
        Assert.Equal(2, legacyRef.MappedWardCount);
    }

    [Fact]
    public async Task P2_3_AreaCountsWithTimeFilter_ShouldMatchExactSearchResultsWhenClickingWardOrLegacyChip()
    {
        var recruiter = new Recruiter { Id = "rec-p23", CompanyName = "Campus Bistro", IsVerified = true };
        var category = new Category { Id = 1, Name = "F&B" };

        // 1. Tin CHỈ có ca sáng tại Phường Cầu Giấy -> khi lọc Ca tối (17:30-23:59) KHÔNG được đếm trên chip lẫn khi bấm chip
        var morningOnly = CreateShiftJob(301, "Ca sáng Cầu Giấy", 21.0368, 105.7832, recruiter, category, vacancies: 3, address: "241 Xuân Thủy, Phường Cầu Giấy, Hà Nội");
        morningOnly.ProvinceCode = "01";
        morningOnly.WardCode = "00166";
        morningOnly.LegacyDistrictCode = "005";
        morningOnly.JobTimeSlots.First().StartTime = new TimeSpan(7, 30, 0);
        morningOnly.JobTimeSlots.First().EndTime = new TimeSpan(11, 30, 0);

        // 2. Tin ca tối có WardCode = 00166
        var eveningCoded = CreateShiftJob(302, "Ca tối Cầu Giấy có mã", 21.0369, 105.7833, recruiter, category, vacancies: 2, address: "245 Xuân Thủy, Phường Cầu Giấy, Hà Nội");
        eveningCoded.ProvinceCode = "01";
        eveningCoded.WardCode = "00166";
        eveningCoded.LegacyDistrictCode = "005";

        // 3. Tin ca tối CHƯA có WardCode nhưng địa chỉ ghi rõ "Phường Cầu Giấy"
        var eveningExplicitWardText = CreateShiftJob(303, "Ca tối ghi rõ Phường Cầu Giấy", 21.0370, 105.7835, recruiter, category, vacancies: 4, address: "250 Xuân Thủy, Phường Cầu Giấy, Hà Nội");
        eveningExplicitWardText.ProvinceCode = "01";
        eveningExplicitWardText.WardCode = null;
        eveningExplicitWardText.LegacyDistrictCode = "005";

        // 4. Tin ca tối chỉ có quận cũ "Cầu Giấy" (KHÔNG có "Phường Cầu Giấy", WardCode = null) ->
        // thuộc Quận Cầu Giấy cũ (005) nhưng KHÔNG được tự ý tính vào Phường Cầu Giấy mới (00166)!
        var eveningLegacyOnly = CreateShiftJob(304, "Ca tối chỉ có quận Cầu Giấy", 21.0450, 105.7920, recruiter, category, vacancies: 5, address: "15 Ngõ 130 Xuân Thủy, Cầu Giấy, Hà Nội");
        eveningLegacyOnly.ProvinceCode = "01";
        eveningLegacyOnly.WardCode = null;
        eveningLegacyOnly.LegacyDistrictCode = "005";

        var catalog = new AdminCatalogSnapshot(
            Provinces: [new AdminProvince { Code = "01", Name = "Thành phố Hà Nội", IsMajor = true }],
            Wards: [new AdminWard { Code = "00166", ProvinceCode = "01", Name = "Phường Cầu Giấy" }],
            LegacyDistricts: [new LegacyDistrict { Code = "005", ProvinceCode = "01", Name = "Quận Cầu Giấy" }],
            WardLegacyDistricts: [new WardLegacyDistrict { WardCode = "00166", LegacyDistrictCode = "005", IsPrimary = true }],
            Campuses: []);

        var repo = new StubCatalogDiscoveryRepo([morningOnly, eveningCoded, eveningExplicitWardText, eveningLegacyOnly], [], catalog);
        var searchHandler = new SearchJobDiscoveryHandler(repo, new AnonUser(), new FixedClock(FixedNowUtc));
        var areaCountsHandler = new GetAreaCountsHandler(repo, new FixedClock(FixedNowUtc));

        var eveningFilter = new JobDiscoveryFilterDto(
            ProvinceCode: "01",
            WorkDate: Tomorrow,
            StartTime: new TimeSpan(17, 30, 0),
            EndTime: new TimeSpan(23, 59, 59));

        var wardCounts = (await areaCountsHandler.HandleAsync(new GetAreaCountsQuery("01", "ward", eveningFilter))).Value!;
        var wardChip = Assert.Single(wardCounts.Items, x => x.Code == "00166");
        var wardClickRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: eveningFilter with { WardCode = "00166", DistrictName = "Phường Cầu Giấy" }))).Value!;

        Assert.Equal(2, wardChip.JobCount); // Chỉ 302 và 303 (loại 301 ca sáng và loại 304 chỉ ghi quận cũ)
        Assert.Equal(wardChip.JobCount, wardClickRes.Totals.JobCount);
        Assert.Equal(wardChip.OpenVacancies, wardClickRes.Totals.OpenVacancies);

        var legacyCounts = (await areaCountsHandler.HandleAsync(new GetAreaCountsQuery("01", "legacyDistrict", eveningFilter))).Value!;
        var legacyChip = Assert.Single(legacyCounts.Items, x => x.Code == "005");
        var legacyClickRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: eveningFilter with { LegacyDistrictCode = "005", LegacyDistrictName = "Quận Cầu Giấy" }))).Value!;

        Assert.Equal(3, legacyChip.JobCount); // 302 + 303 + 304 (loại 301 ca sáng)
        Assert.Equal(legacyChip.JobCount, legacyClickRes.Totals.JobCount);
        Assert.Equal(legacyChip.OpenVacancies, legacyClickRes.Totals.OpenVacancies);
    }

    [Fact]
    public async Task P2_5_GridModeAtZoom16_SameLocationKeyAcrossCellEdge_ShouldNeverDoubleCountLocation()
    {
        var recruiter = new Recruiter { Id = "rec-grid", CompanyName = "Edge Plaza", IsVerified = true };
        var category = new Category { Id = 1, Name = "F&B" };

        // Hai tin cách nhau 0.00002 độ quanh biên 21.0375 (cellDeg = 0.0025 ở zoom 16 -> 21.0375 / 0.0025 = 8415).
        // Cả 2 có cùng LocationKey = "21.0375:105.7845" nên phải rơi vào ĐÚNG 1 ô lưới với LocationCount = 1.
        var jobA = CreateShiftJob(401, "Quán tầng 1", 21.03749, 105.78450, recruiter, category, vacancies: 2);
        var jobB = CreateShiftJob(402, "Quán tầng 2", 21.03751, 105.78450, recruiter, category, vacancies: 3);

        var repo = new StubCatalogDiscoveryRepo([jobA, jobB], [], AdminCatalogSnapshot.Empty);
        var searchHandler = new SearchJobDiscoveryHandler(repo, new AnonUser(), new FixedClock(FixedNowUtc));

        var gridRes = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Zoom: 16.0,
            ForceGridMode: true))).Value!;

        Assert.Equal("grid", gridRes.Mode);
        Assert.Equal(2, gridRes.Totals.JobCount);
        Assert.Equal(1, gridRes.Totals.LocationCount);
        Assert.NotNull(gridRes.Grid);
        Assert.Equal(gridRes.Totals.LocationCount, gridRes.Grid!.Sum(c => c.LocationCount));
        Assert.Equal(gridRes.Totals.JobCount, gridRes.Grid!.Sum(c => c.JobCount));
        var onlyCell = Assert.Single(gridRes.Grid!);
        Assert.Equal(1, onlyCell.LocationCount);
        Assert.Equal(2, onlyCell.JobCount);
        Assert.Equal(5, onlyCell.OpenVacancies);
    }

    private static Job CreateShiftJob(
        long id,
        string title,
        double lat,
        double lng,
        Recruiter recruiter,
        Category category,
        int vacancies,
        string address = "Hà Nội")
    {
        var job = new Job
        {
            Id = id,
            RecruiterId = recruiter.Id,
            Recruiter = recruiter,
            CategoryId = category.Id,
            Category = category,
            Title = title,
            Description = title,
            Address = address,
            Location = Geo.CreatePoint(new Coordinate(lng, lat)),
            LocationSource = JobLocationSource.GeocodedAddress,
            JobType = JobType.SpecificShift,
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = FixedNowUtc.AddHours(-2)
        };
        job.JobTimeSlots =
        [
            new JobTimeSlot
            {
                Id = id * 100 + 1,
                JobId = id,
                Job = job,
                WorkDate = Tomorrow,
                StartTime = new TimeSpan(18, 0, 0),
                EndTime = new TimeSpan(22, 0, 0),
                Vacancies = vacancies
            }
        ];
        return job;
    }

    private sealed class StubCatalogDiscoveryRepo(
        IReadOnlyList<Job> onsite,
        IReadOnlyList<Job> remote,
        AdminCatalogSnapshot catalog) : IJobDiscoveryReadRepository
    {
        public Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
            JobDiscoveryRepositoryQuery query,
            DateTime nowUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new JobDiscoveryQueryCandidates(onsite, remote));

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(
            string jobSeekerId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new HashSet<long>());

        public Task<AdminCatalogSnapshot> GetAdminCatalogSnapshotAsync(
            string? provinceCode = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog);
    }

    private sealed class StubJobListRepo(IReadOnlyList<Job> jobs) : IJobRepository
    {
        public Task<IReadOnlyList<Job>> SearchActiveJobsAsync(JobSearchCriteriaDto criteria, CancellationToken cancellationToken = default) =>
            Task.FromResult(jobs);

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new HashSet<long>());

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<Job?>(null);
        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<Job?>(null);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult(jobs);
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>([]);
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>([]);
        public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(
            string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus,
            int pageNumber, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<(IReadOnlyList<Job>, int)>(([], 0));
    }

    private sealed class AnonUser : ICurrentUser
    {
        public string? UserId => null;
        public string? Email => null;
        public string? Role => null;
        public string? SessionId => null;
        public bool IsAuthenticated => false;
    }

    private sealed class FixedClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
    }
}

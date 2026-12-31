using System.Data.Common;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.JobDiscovery.Queries.GetLocationJobs;
using CampusJob.Application.Features.JobDiscovery.Queries.SearchJobDiscovery;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.TrackAsia;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Integration.Tests;

public sealed class JobDiscoveryMySqlTests(ApplicationMySqlTestDatabase database)
    : IClassFixture<ApplicationMySqlTestDatabase>
{
    [Fact]
    public async Task GetPublicDiscoveryCandidatesAsync_Viewport_EmitsSpatialContainsQueryOnMySqlProvider()
    {
        var capture = new SqlCaptureInterceptor();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql(
                "Server=localhost;Database=unused;User=test;",
                new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnectionInterceptor(), capture)
            .Options);

        var repo = new JobDiscoveryReadRepository(context);
        var res = await repo.GetPublicDiscoveryCandidatesAsync(
            new(new(), new ViewportBoundsDto(20.98, 105.74, 21.06, 105.86)),
            DateTime.UtcNow);

        Assert.Empty(res.OnsiteJobs);
        Assert.NotEmpty(capture.Commands);
        Assert.Contains("ST_Contains", capture.Commands[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetJobForApplicantJourneyAsync_OnMySqlProvider_IgnoresVisibilityButNotRejectedModeration()
    {
        var capture = new SqlCaptureInterceptor();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql(
                "Server=localhost;Database=unused;User=test;",
                new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new OfflineConnectionInterceptor(), capture)
            .Options);

        // Reader giả không dựng được cả đối tượng; ở đây chỉ cần câu SQL đã được sinh ra.
        await Record.ExceptionAsync(() => new JobDiscoveryReadRepository(context).GetJobForApplicantJourneyAsync(41));

        var sql = capture.Commands[0];
        var filter = sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..sql.IndexOf("LIMIT", StringComparison.Ordinal)];
        Assert.Contains("ai_moderation_status", filter);
        Assert.Contains("manager_moderation_status", filter);
        Assert.DoesNotContain("is_hidden", filter);
        Assert.DoesNotContain("expired_at", filter);
    }

    [ApplicationMySqlFact]
    public async Task SearchAndLocationJobs_OnRealMySql_PreservesPointAxisOrderAndCoLocatedCounts()
    {
        await using var context = database.Context();
        var suffix = Guid.NewGuid().ToString("N");
        var recruiterRole = await context.Roles.SingleAsync(r => r.Name == "RECRUITER");
        var factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var recruiterId = "rec_map_" + suffix;

        var category = new Category { Name = "map-cat-" + suffix };
        var recruiter = new Recruiter
        {
            Id = recruiterId,
            CompanyName = "Campus Coffee",
            IsVerified = true,
            Location = factory.CreatePoint(new Coordinate(105.7832, 21.0368)),
            User = new User
            {
                Id = recruiterId,
                Username = recruiterId,
                Email = recruiterId + "@example.test",
                Role = recruiterRole,
                AccountStatus = AccountStatus.Active
            }
        };

        context.Categories.Add(category);
        context.Recruiters.Add(recruiter);
        await context.SaveChangesAsync();

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

        // 2 tin Hà Nội cùng tòa nhà (X = lng = 105.7832, Y = lat = 21.0368)
        var hanoiHourly = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Pha chế ca tối",
            Description = "Pha chế",
            Address = "241 Xuân Thủy, Cầu Giấy, Hà Nội",
            Location = factory.CreatePoint(new Coordinate(105.7832, 21.0368)),
            JobType = JobType.SpecificShift,
            IsRemote = false,
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(8),
                    EndTime = TimeSpan.FromHours(12),
                    Vacancies = 3
                },
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(18),
                    EndTime = TimeSpan.FromHours(22),
                    Vacancies = 2
                }
            }
        };

        var hanoiShift = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Thu ngân theo ca",
            Description = "Thu ngân",
            Address = "241 Xuân Thủy, Cầu Giấy, Hà Nội",
            Location = factory.CreatePoint(new Coordinate(105.7832, 21.0368)),
            JobType = JobType.SpecificShift,
            IsRemote = false,
            Salary = 180000m,
            SalaryType = SalaryType.Shift,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(18),
                    EndTime = TimeSpan.FromHours(22),
                    Vacancies = 1
                }
            }
        };

        // 1 tin ở TP.HCM -> không được lọt vào khung nhìn Hà Nội (chốt thứ tự trục X=lng, Y=lat)
        var hcmcJob = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Phục vụ Quận 1",
            Description = "TP.HCM",
            Address = "Nguyễn Huệ, Quận 1, TP.HCM",
            Location = factory.CreatePoint(new Coordinate(106.7009, 10.7769)),
            JobType = JobType.SpecificShift,
            IsRemote = false,
            Salary = 32000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(18),
                    EndTime = TimeSpan.FromHours(22),
                    Vacancies = 4
                }
            }
        };

        context.Jobs.AddRange(hanoiHourly, hanoiShift, hcmcJob);
        await context.SaveChangesAsync();

        var repo = new JobDiscoveryReadRepository(context);
        var anon = new AnonymousUser();
        var searchHandler = new SearchJobDiscoveryHandler(repo, anon);
        var locationHandler = new GetLocationJobsHandler(repo, anon);

        var hanoiViewport = new ViewportBoundsDto(20.98, 105.74, 21.08, 105.86);
        var res = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Viewport,
            Viewport: hanoiViewport,
            Filters: new JobDiscoveryFilterDto(CategoryIds: [category.Id], StartTime: TimeSpan.FromHours(18))))).Value!;

        Assert.Equal(2, res.Totals.JobCount);
        Assert.Equal(1, res.Totals.LocationCount);
        Assert.Equal(2, res.Totals.OpenShiftCount); // Chỉ tính ca tối (1 ca của hanoiHourly + 1 ca của hanoiShift)
        Assert.Equal(3, res.Totals.OpenVacancies);  // 2 chỗ + 1 chỗ = 3 chỗ (bỏ qua 3 chỗ ca sáng!)

        var pin = Assert.Single(res.Locations!);
        Assert.Equal("21.0368:105.7832", pin.LocationKey);

        // Lọc chỉ lấy lương Hourly -> mở ghim phải trả đúng 1 tin hanoiHourly
        var hourlyFilter = new JobDiscoveryFilterDto(
            CategoryIds: [category.Id],
            SalaryType: SalaryType.Hourly,
            StartTime: TimeSpan.FromHours(18));

        var pinJobs = (await locationHandler.HandleAsync(new GetLocationJobsRequest(
            LocationKey: pin.LocationKey,
            GeoMode: JobDiscoveryGeoMode.Viewport,
            Viewport: hanoiViewport,
            Filters: hourlyFilter))).Value!;

        Assert.Equal(1, pinJobs.JobCount);
        Assert.Equal(hanoiHourly.Id, Assert.Single(pinJobs.Items).Id);
    }

    [ApplicationMySqlFact]
    public async Task Milestone2_OnRealMySql_TrackAsiaFallback_DryRunAudit_And_Exact3KmRadiusInPointsAndGrid()
    {
        // 1. TrackAsiaLocationService khi thiếu API key phải trả IsFallback = true
        var unconfiguredCfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TrackAsia:ApiKey"] = "YOUR_TRACK_ASIA_API_KEY"
            })
            .Build();
        var trackAsia = new TrackAsiaLocationService(new HttpClient(), unconfiguredCfg, NullLogger<TrackAsiaLocationService>.Instance);
        var fallbackGeo = await trackAsia.GeocodeAddressDetailedAsync("Số 10 Xuân Thủy, Hà Nội");
        Assert.NotNull(fallbackGeo);
        Assert.True(fallbackGeo!.IsFallback);

        await using var context = database.Context();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var recruiterRole = await context.Roles.SingleAsync(r => r.Name == "RECRUITER");
        var factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var recruiterId = "rec_m2_" + suffix;

        if (!await context.AdminProvinces.AnyAsync(p => p.Code == "01"))
        {
            context.AdminProvinces.Add(new AdminProvince { Code = "01", Name = "Thành phố Hà Nội", IsMajor = true });
            await context.SaveChangesAsync();
        }
        if (!await context.AdminWards.AnyAsync(w => w.Code == "00166"))
        {
            context.AdminWards.Add(new AdminWard { Code = "00166", ProvinceCode = "01", Name = "Phường Cầu Giấy" });
            await context.SaveChangesAsync();
        }
        if (!await context.LegacyDistricts.AnyAsync(d => d.Code == "005"))
        {
            context.LegacyDistricts.Add(new LegacyDistrict { Code = "005", ProvinceCode = "01", Name = "Quận Cầu Giấy" });
            await context.SaveChangesAsync();
        }
        if (!await context.WardLegacyDistricts.AnyAsync(m => m.WardCode == "00166" && m.LegacyDistrictCode == "005"))
        {
            context.WardLegacyDistricts.Add(new WardLegacyDistrict { WardCode = "00166", LegacyDistrictCode = "005", IsPrimary = true });
            await context.SaveChangesAsync();
        }

        var category = new Category { Name = "m2-cat-" + suffix };
        var recruiter = new Recruiter
        {
            Id = recruiterId,
            CompanyName = "M2 Coffee",
            IsVerified = true,
            Location = factory.CreatePoint(new Coordinate(105.7832, 21.0368)),
            User = new User
            {
                Id = recruiterId,
                Username = recruiterId,
                Email = recruiterId + "@example.test",
                Role = recruiterRole,
                AccountStatus = AccountStatus.Active
            }
        };
        context.Categories.Add(category);
        context.Recruiters.Add(recruiter);
        await context.SaveChangesAsync();

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        const double centerLat = 21.0368;
        const double centerLng = 105.7832;
        static double LatAtKm(double km) => centerLat + (km / 6371.0) * (180.0 / Math.PI);

        Job MakeRadiusJob(string title, double lat, double lng) => new()
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = title,
            Description = title,
            Address = "Số 241 Xuân Thủy, Quận Cầu Giấy, Hà Nội",
            Location = factory.CreatePoint(new Coordinate(lng, lat)),
            LocationSource = JobLocationSource.LegacyUnverified,
            JobType = JobType.SpecificShift,
            Salary = 29000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(18),
                    EndTime = TimeSpan.FromHours(22),
                    Vacancies = 2
                }
            }
        };

        var j2999 = MakeRadiusJob("M2 2.999km", LatAtKm(2.999), centerLng);
        var j3000 = MakeRadiusJob("M2 3.000km", LatAtKm(3.000), centerLng);
        var j3001 = MakeRadiusJob("M2 3.001km", LatAtKm(3.001), centerLng);
        var jFallback = MakeRadiusJob("M2 Fallback HCMC", 10.77099, 106.68111);
        context.Jobs.AddRange(j2999, j3000, j3001, jFallback);
        await context.SaveChangesAsync();

        // 2. Kiểm toán Dry-Run không được tự ghi xuống DB và không nâng khống LegacyUnverified -> RecruiterConfirmedPin
        var resolver = new AdminAreaResolver(context);
        var auditService = new JobLocationAuditService(context, resolver);

        var dryRun = await auditService.AuditAndClassifyAsync(applyChanges: false);
        Assert.True(dryRun.DryRun);
        var dryItem = Assert.Single(dryRun.Items, x => x.JobId == j2999.Id);
        Assert.Equal(JobLocationSource.LegacyUnverified, dryItem.ProposedLocationSource);
        Assert.Equal("01", dryItem.ProposedProvinceCode);
        Assert.Equal("005", dryItem.ProposedLegacyDistrictCode);

        var unchangedInDb = await context.Jobs.AsNoTracking().SingleAsync(j => j.Id == j2999.Id);
        Assert.Null(unchangedInDb.ProvinceCode); // Dry-run không ghi DB

        var applied = await auditService.AuditAndClassifyAsync(applyChanges: true);
        Assert.False(applied.DryRun);
        var updatedFallback = await context.Jobs.AsNoTracking().SingleAsync(j => j.Id == jFallback.Id);
        Assert.Equal(JobLocationSource.FallbackCoordinate, updatedFallback.LocationSource);

        // 3. Bán kính 3.000 km trên MySQL thật ở cả points và grid
        var repo = new JobDiscoveryReadRepository(context);
        var searchHandler = new SearchJobDiscoveryHandler(repo, new AnonymousUser());
        var rc = new RadiusCenterDto(centerLat, centerLng, 3.0, "ĐHQGHN", "campus");
        var catFilter = new JobDiscoveryFilterDto(CategoryIds: [category.Id]);

        var pts = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: rc,
            Filters: catFilter))).Value!;

        var grd = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: rc,
            Filters: catFilter,
            ForceGridMode: true))).Value!;

        Assert.Equal(2, pts.Totals.JobCount);
        Assert.Equal(2, grd.Totals.JobCount);
        Assert.Equal(pts.Totals.JobCount, pts.Locations!.Sum(l => l.JobCount));
        Assert.Equal(grd.Totals.JobCount, grd.Grid!.Sum(g => g.JobCount));
        Assert.Contains(pts.ListPage.Items, x => x.Id == j2999.Id);
        Assert.Contains(pts.ListPage.Items, x => x.Id == j3000.Id);
        Assert.DoesNotContain(pts.ListPage.Items, x => x.Id == j3001.Id);
    }

    [ApplicationMySqlFact]
    public async Task P1_2_And_P2_3_OnRealMySql_AmbiguousWardAndDistrict_LeavesAmbiguousCodeNull_AndMatchesAreaCountsAndRadius()
    {
        await using var context = database.Context();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var recruiterRole = await context.Roles.SingleAsync(r => r.Name == "RECRUITER");
        var factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var recruiterId = "rec_m2_" + suffix;

        // Đảm bảo dữ liệu danh mục thực tế có Phường Hồng Hà (00097) ánh xạ tới CẢ Hoàn Kiếm (002) & Tây Hồ (003),
        // và Quận Cầu Giấy (005) ánh xạ tới 2 phường mới (00166, 00160)
        if (!await context.AdminProvinces.AnyAsync(p => p.Code == "01"))
            context.AdminProvinces.Add(new AdminProvince { Code = "01", Name = "Thành phố Hà Nội", IsMajor = true });
        if (!await context.AdminWards.AnyAsync(w => w.Code == "00097"))
            context.AdminWards.Add(new AdminWard { Code = "00097", ProvinceCode = "01", Name = "Phường Hồng Hà" });
        if (!await context.AdminWards.AnyAsync(w => w.Code == "00166"))
            context.AdminWards.Add(new AdminWard { Code = "00166", ProvinceCode = "01", Name = "Phường Cầu Giấy" });
        if (!await context.AdminWards.AnyAsync(w => w.Code == "00160"))
            context.AdminWards.Add(new AdminWard { Code = "00160", ProvinceCode = "01", Name = "Phường Nghĩa Đô" });
        if (!await context.LegacyDistricts.AnyAsync(d => d.Code == "002"))
            context.LegacyDistricts.Add(new LegacyDistrict { Code = "002", ProvinceCode = "01", Name = "Quận Hoàn Kiếm" });
        if (!await context.LegacyDistricts.AnyAsync(d => d.Code == "003"))
            context.LegacyDistricts.Add(new LegacyDistrict { Code = "003", ProvinceCode = "01", Name = "Quận Tây Hồ" });
        if (!await context.LegacyDistricts.AnyAsync(d => d.Code == "005"))
            context.LegacyDistricts.Add(new LegacyDistrict { Code = "005", ProvinceCode = "01", Name = "Quận Cầu Giấy" });
        await context.SaveChangesAsync();

        if (!await context.WardLegacyDistricts.AnyAsync(m => m.WardCode == "00097" && m.LegacyDistrictCode == "002"))
            context.WardLegacyDistricts.Add(new WardLegacyDistrict { WardCode = "00097", LegacyDistrictCode = "002", IsPrimary = true });
        if (!await context.WardLegacyDistricts.AnyAsync(m => m.WardCode == "00097" && m.LegacyDistrictCode == "003"))
            context.WardLegacyDistricts.Add(new WardLegacyDistrict { WardCode = "00097", LegacyDistrictCode = "003", IsPrimary = false });
        if (!await context.WardLegacyDistricts.AnyAsync(m => m.WardCode == "00166" && m.LegacyDistrictCode == "005"))
            context.WardLegacyDistricts.Add(new WardLegacyDistrict { WardCode = "00166", LegacyDistrictCode = "005", IsPrimary = true });
        if (!await context.WardLegacyDistricts.AnyAsync(m => m.WardCode == "00160" && m.LegacyDistrictCode == "005"))
            context.WardLegacyDistricts.Add(new WardLegacyDistrict { WardCode = "00160", LegacyDistrictCode = "005", IsPrimary = true });
        await context.SaveChangesAsync();

        var resolver = new AdminAreaResolver(context);

        // Case A: Phường Hồng Hà (00097) KHÔNG ghi quận cũ -> phải giữ LegacyDistrictCode = null (không được đoán Hoàn Kiếm 002 theo IsPrimary!)
        var hongHaAmbiguous = await resolver.ResolveJobAreaAsync(21.0450, 105.8520, "Số 12 Đường ven sông, Phường Hồng Hà, Hà Nội");
        Assert.Equal("01", hongHaAmbiguous.ProvinceCode);
        Assert.Equal("00097", hongHaAmbiguous.WardCode);
        Assert.Null(hongHaAmbiguous.LegacyDistrictCode);

        // Case B: Phường Hồng Hà có ghi rõ Quận Tây Hồ -> xác định rõ LegacyDistrictCode = 003
        var hongHaExplicit = await resolver.ResolveJobAreaAsync(21.0550, 105.8400, "Số 12 An Dương, Phường Hồng Hà, Quận Tây Hồ, Hà Nội");
        Assert.Equal("00097", hongHaExplicit.WardCode);
        Assert.Equal("003", hongHaExplicit.LegacyDistrictCode);

        // Case C: Địa chỉ chỉ ghi "Quận Cầu Giấy" (có >= 2 phường mới) -> phải giữ WardCode = null (không đoán theo LabelPoint/phường đầu!)
        var cauGiayOnly = await resolver.ResolveJobAreaAsync(21.0375, 105.7845, "Số 15 Ngõ 130 Xuân Thủy, Cầu Giấy, Hà Nội");
        Assert.Equal("01", cauGiayOnly.ProvinceCode);
        Assert.Equal("005", cauGiayOnly.LegacyDistrictCode);
        Assert.Null(cauGiayOnly.WardCode);

        // Case D: Kiểm chứng đồng bộ trên MySQL thật với tin tại Phường Hồng Hà (ghim + bán kính 3km + chip area-counts + bấm chip)
        var category = new Category { Name = "m2-cat-" + suffix };
        var recruiter = new Recruiter
        {
            Id = recruiterId,
            CompanyName = "Riverside Cafe",
            IsVerified = true,
            Location = factory.CreatePoint(new Coordinate(105.8520, 21.0450)),
            User = new User
            {
                Id = recruiterId,
                Username = recruiterId,
                Email = recruiterId + "@example.test",
                Role = recruiterRole,
                AccountStatus = AccountStatus.Active
            }
        };
        context.Categories.Add(category);
        context.Recruiters.Add(recruiter);
        await context.SaveChangesAsync();

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var hongHaJob = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Phục vụ ven sông Hồng Hà",
            Description = "Ca tối ven sông",
            Address = "Số 12 Đường ven sông, Phường Hồng Hà, Hà Nội",
            Location = factory.CreatePoint(new Coordinate(105.8520, 21.0450)),
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            ProvinceCode = hongHaAmbiguous.ProvinceCode,
            WardCode = hongHaAmbiguous.WardCode,
            LegacyDistrictCode = hongHaAmbiguous.LegacyDistrictCode,
            AreaResolvedBy = hongHaAmbiguous.ResolvedBy,
            JobType = JobType.SpecificShift,
            Salary = 31000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(18),
                    EndTime = TimeSpan.FromHours(22),
                    Vacancies = 2
                }
            }
        };
        context.Jobs.Add(hongHaJob);
        await context.SaveChangesAsync();

        var repo = new JobDiscoveryReadRepository(context);
        var searchHandler = new SearchJobDiscoveryHandler(repo, new AnonymousUser());
        var areaCountsHandler = new CampusJob.Application.Features.JobDiscovery.Queries.GetAreaCounts.GetAreaCountsHandler(repo);
        var catEveningFilter = new JobDiscoveryFilterDto(
            ProvinceCode: "01",
            CategoryIds: [category.Id],
            StartTime: new TimeSpan(17, 30, 0),
            EndTime: new TimeSpan(23, 59, 59));

        // 1. Bán kính 3 km quanh (21.0450, 105.8520) -> thấy đúng tin Hồng Hà; bán kính 3 km quanh Cầu Giấy -> 0 tin
        var nearHongHa = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: new RadiusCenterDto(21.0450, 105.8520, 3.0, "Hồng Hà", "custom"),
            Filters: catEveningFilter))).Value!;
        Assert.Equal(1, nearHongHa.Totals.JobCount);

        var nearCauGiay = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: new RadiusCenterDto(21.0375, 105.7845, 3.0, "Cầu Giấy", "campus"),
            Filters: catEveningFilter))).Value!;
        Assert.Equal(0, nearCauGiay.Totals.JobCount);

        // 2. Chip area-counts (cả cấp ward và legacyDistrict) khớp 100% khi bấm chip, và lọc Ca sáng trả 0!
        var wardCountsEvening = (await areaCountsHandler.HandleAsync(
            new GetAreaCountsQuery("01", "ward", catEveningFilter))).Value!;
        var hongHaChip = Assert.Single(wardCountsEvening.Items, i => i.Code == "00097");
        var hongHaClick = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: catEveningFilter with { WardCode = "00097", DistrictName = "Phường Hồng Hà" }))).Value!;
        Assert.Equal(1, hongHaChip.JobCount);
        Assert.Equal(hongHaChip.JobCount, hongHaClick.Totals.JobCount);

        var legacyCountsEvening = (await areaCountsHandler.HandleAsync(
            new GetAreaCountsQuery("01", "legacyDistrict", catEveningFilter))).Value!;
        foreach (var legacyChip in legacyCountsEvening.Items)
        {
            var clickLegacy = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
                GeoMode: JobDiscoveryGeoMode.AdminArea,
                Filters: catEveningFilter with { LegacyDistrictCode = legacyChip.Code, LegacyDistrictName = legacyChip.Name }))).Value!;
            Assert.Equal(legacyChip.JobCount, clickLegacy.Totals.JobCount);
        }
        // Vì Phường Hồng Hà (00097) thuộc cả Hoàn Kiếm (002) & Tây Hồ (003) và LegacyDistrictCode giữ trống (null),
        // cả 2 quận cũ đều thấy tin này đối xứng thay vì bị đoán nhầm sang chỉ Hoàn Kiếm!
        Assert.Contains(legacyCountsEvening.Items, i => i.Code == "002" && i.JobCount == 1);
        Assert.Contains(legacyCountsEvening.Items, i => i.Code == "003" && i.JobCount == 1);

        var morningFilter = catEveningFilter with { StartTime = new TimeSpan(6, 0, 0), EndTime = new TimeSpan(11, 0, 0) };
        var wardCountsMorning = (await areaCountsHandler.HandleAsync(
            new GetAreaCountsQuery("01", "ward", morningFilter))).Value!;
        Assert.Empty(wardCountsMorning.Items);
    }

    [ApplicationMySqlFact]
    public async Task Gate2ClosingCases_OnRealMySql_FallbackLookupNeverCreatesConfirmedPin_AndRealConfirmedPinAppearsWithin3Km()
    {
        await using var context = database.Context();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var recruiterRole = await context.Roles.SingleAsync(r => r.Name == "RECRUITER");
        var factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        var recruiterId = "rec_m2_" + suffix;

        if (!await context.AdminProvinces.AnyAsync(p => p.Code == "01"))
            context.AdminProvinces.Add(new AdminProvince { Code = "01", Name = "Thành phố Hà Nội", IsMajor = true });
        if (!await context.LegacyDistricts.AnyAsync(d => d.Code == "006"))
            context.LegacyDistricts.Add(new LegacyDistrict { Code = "006", ProvinceCode = "01", Name = "Quận Đống Đa" });
        await context.SaveChangesAsync();

        var category = new Category { Name = "m2-cat-" + suffix };
        var recruiter = new Recruiter
        {
            Id = recruiterId,
            CompanyName = "Chùa Bộc Coffee",
            IsVerified = true,
            Location = factory.CreatePoint(new Coordinate(105.8286, 21.0091)),
            User = new User
            {
                Id = recruiterId,
                Username = recruiterId,
                Email = recruiterId + "@example.test",
                Role = recruiterRole,
                AccountStatus = AccountStatus.Active
            }
        };
        context.Categories.Add(category);
        context.Recruiters.Add(recruiter);
        await context.SaveChangesAsync();

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

        // CA 1: Tra địa chỉ thất bại (TrackAsia không cấu hình -> trả IsFallback = true ở Cao Thắng, TP.HCM)
        // -> KHÔNG được sinh RecruiterConfirmedPin và KHÔNG được xuất hiện trên bản đồ / bán kính 3km!
        var unconfiguredCfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["TrackAsia:ApiKey"] = "YOUR_TRACK_ASIA_API_KEY" })
            .Build();
        var trackAsia = new TrackAsiaLocationService(new HttpClient(), unconfiguredCfg, NullLogger<TrackAsiaLocationService>.Instance);
        var fallbackGeo = await trackAsia.GeocodeAddressDetailedAsync("Số 12 Chùa Bộc, Quận Đống Đa, Hà Nội");
        Assert.NotNull(fallbackGeo);
        Assert.True(fallbackGeo!.IsFallback);

        var fallbackJob = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Tin tra địa chỉ thất bại (Fallback)",
            Description = "Không được hiện ghim",
            Address = "Số 12 Chùa Bộc, Quận Đống Đa, Hà Nội",
            Location = factory.CreatePoint(new Coordinate(fallbackGeo.Longitude, fallbackGeo.Latitude)),
            LocationSource = JobLocationSource.FallbackCoordinate,
            LocationConfirmedAtUtc = null,
            ProvinceCode = null,
            WardCode = null,
            LegacyDistrictCode = null,
            AreaResolvedBy = JobAreaResolutionSource.Unresolved,
            JobType = JobType.SpecificShift,
            Salary = 30000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(18),
                    EndTime = TimeSpan.FromHours(22),
                    Vacancies = 2
                }
            }
        };

        // CA 2: Nhà tuyển dụng chọn GHIM THẬT tại Đống Đa (21.0091, 105.8286) -> lưu RecruiterConfirmedPin
        // và xuất hiện chính xác trong bán kính 3km quanh vị trí đó!
        var resolver = new AdminAreaResolver(context);
        var resolvedDongDa = await resolver.ResolveJobAreaAsync(21.0091, 105.8286, "Số 12 Chùa Bộc, Quận Đống Đa, Hà Nội");
        Assert.Equal("01", resolvedDongDa.ProvinceCode);
        Assert.Equal("006", resolvedDongDa.LegacyDistrictCode);

        var confirmedJob = new Job
        {
            RecruiterId = recruiter.Id,
            CategoryId = category.Id,
            Title = "Tin đã chọn ghim thật Chùa Bộc",
            Description = "Ghim thật Đống Đa",
            Address = "Số 12 Chùa Bộc, Quận Đống Đa, Hà Nội",
            Location = factory.CreatePoint(new Coordinate(105.8286, 21.0091)),
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            LocationConfirmedAtUtc = DateTime.UtcNow,
            ProvinceCode = resolvedDongDa.ProvinceCode,
            WardCode = resolvedDongDa.WardCode,
            LegacyDistrictCode = resolvedDongDa.LegacyDistrictCode,
            AreaResolvedBy = resolvedDongDa.ResolvedBy,
            JobType = JobType.SpecificShift,
            Salary = 32000m,
            SalaryType = SalaryType.Hourly,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots =
            {
                new JobTimeSlot
                {
                    WorkDate = futureDate,
                    StartTime = TimeSpan.FromHours(18),
                    EndTime = TimeSpan.FromHours(22),
                    Vacancies = 3
                }
            }
        };

        context.Jobs.AddRange(fallbackJob, confirmedJob);
        await context.SaveChangesAsync();

        var repo = new JobDiscoveryReadRepository(context);
        var searchHandler = new SearchJobDiscoveryHandler(repo, new AnonymousUser());
        var catFilter = new JobDiscoveryFilterDto(CategoryIds: [category.Id]);

        // 1. Quanh vị trí fallback TP.HCM (10.77099, 106.68111) bán kính 3km -> 0 tin!
        var aroundFallbackHcmc = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: new RadiusCenterDto(10.77099, 106.68111, 3.0, "Cao Thắng", "custom"),
            Filters: catFilter))).Value!;
        Assert.Equal(0, aroundFallbackHcmc.Totals.JobCount);

        // 2. Quanh Cầu Giấy (21.0375, 105.7845) bán kính 3km -> 0 tin (Chùa Bộc cách ~5.6km)!
        var aroundCauGiay = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: new RadiusCenterDto(21.0375, 105.7845, 3.0, "ĐHQGHN", "campus"),
            Filters: catFilter))).Value!;
        Assert.Equal(0, aroundCauGiay.Totals.JobCount);

        // 3. Quanh ghim thật Đống Đa (21.0091, 105.8286) bán kính 3km -> đúng 1 tin đã xác nhận ghim!
        var aroundDongDa = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Radius,
            RadiusCenter: new RadiusCenterDto(21.0091, 105.8286, 3.0, "HV Ngân hàng - Chùa Bộc", "campus"),
            Filters: catFilter))).Value!;
        Assert.Equal(1, aroundDongDa.Totals.JobCount);
        Assert.Equal(confirmedJob.Id, Assert.Single(aroundDongDa.ListPage.Items).Id);
        var pin = Assert.Single(aroundDongDa.Locations!);
        Assert.Equal("21.0091:105.8286", pin.LocationKey);
        Assert.True(pin.HasVerifiedPin);
        Assert.Equal(JobLocationSource.RecruiterConfirmedPin, pin.PrimaryLocationSource);
    }

    private sealed class AnonymousUser : ICurrentUser
    {
        public string? UserId => null;
        public string? Email => null;
        public string? Role => null;
        public string? SessionId => null;
        public bool IsAuthenticated => false;
    }

    private sealed class OfflineConnectionInterceptor : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class SqlCaptureInterceptor : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            var table = new System.Data.DataTable();
            table.Columns.Add("id", typeof(long));
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}

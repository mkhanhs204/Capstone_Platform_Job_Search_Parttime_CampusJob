using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobDiscovery.DTOs;
using CampusJob.Application.Features.JobDiscovery.Queries.GetLocationJobs;
using CampusJob.Application.Features.JobDiscovery.Queries.SearchJobDiscovery;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Application.Tests;

public sealed class JobDiscoveryHandlersTests
{
    private static readonly GeometryFactory Geo = new(new PrecisionModel(), 4326);
    private static readonly DateTime FixedNowUtc = new(2026, 11, 24, 2, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Tomorrow = new(2026, 11, 25);

    [Fact]
    public async Task SearchAndLocationJobs_NuclearDataset_ShouldPreserveTotalsGroupCoLocatedFilterShiftsAndPaginateDeterministically()
    {
        var repo = BuildNuclearDatasetRepository();
        var clock = new FixedClock(FixedNowUtc);
        var anon = new StubCurrentUser();
        var searchHandler = new SearchJobDiscoveryHandler(repo, anon, clock);
        var locationHandler = new GetLocationJobsHandler(repo, anon, clock);

        // 1. Trang 1 không lọc: 12 tin onsite hợp lệ tại 11 địa điểm, 1 tin remote, loại 2 tin tọa độ fallback/(0,0)
        var page1Res = await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Page: 1,
            PageSize: 10,
            IncludeMapFeatures: true));

        Assert.True(page1Res.IsSuccess);
        var page1 = page1Res.Value!;
        Assert.Equal("points", page1.Mode);
        Assert.Equal(12, page1.Totals.JobCount);
        Assert.Equal(11, page1.Totals.LocationCount);
        Assert.Equal(1, page1.Totals.RemoteJobCount);
        Assert.NotNull(page1.Locations);
        Assert.Equal(11, page1.Locations!.Count);

        // BR-JMAP-04: tổng jobCount trên toàn bộ ghim bằng đúng totals.jobCount của cùng appliedScope
        Assert.Equal(page1.Totals.JobCount, page1.Locations.Sum(l => l.JobCount));
        Assert.Equal(page1.Totals.OpenShiftCount, page1.Locations.Sum(l => l.OpenShiftCount));
        Assert.Equal(page1.Totals.OpenVacancies, page1.Locations.Sum(l => l.OpenVacancies));

        // Kiểm tra điểm trùng tọa độ 241 Xuân Thủy (Job #1 Hourly 32K/h 2 chỗ + Job #2 Monthly 8tr 1 chỗ)
        var coLocatedPin = Assert.Single(page1.Locations, l => l.LocationKey == "21.0368:105.7832");
        Assert.Equal(2, coLocatedPin.JobCount);
        Assert.Equal(2, coLocatedPin.OpenShiftCount);
        Assert.Equal(3, coLocatedPin.OpenVacancies);
        Assert.Equal(32000m, coLocatedPin.MinHourly); // Monthly 8tr không được tính vào MinHourly

        // 2. Trang 2 với includeMapFeatures = false: không gửi lại mảng Locations, không trùng/sót ID với Trang 1
        var page2Res = await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Page: 2,
            PageSize: 10,
            IncludeMapFeatures: false));

        var page2 = page2Res.Value!;
        Assert.Null(page2.Locations);
        Assert.Equal(12, page2.Totals.JobCount);
        Assert.Equal(10, page1.ListPage.Items.Count);
        Assert.Equal(2, page2.ListPage.Items.Count);

        var combinedIds = page1.ListPage.Items.Select(i => i.Id)
            .Concat(page2.ListPage.Items.Select(i => i.Id))
            .ToArray();
        Assert.Equal(12, combinedIds.Distinct().Count());
        Assert.DoesNotContain(14L, combinedIds); // HCMC unconfigured fallback bị chặn
        Assert.DoesNotContain(15L, combinedIds); // (0,0) bị chặn

        // 3. Lọc lương minSalary=25000 & maxSalary=40000 tại tòa nhà 241 Xuân Thủy -> chỉ còn đúng Job #1 (32K/h), loại Job #2 (8tr/80h = 100K/h)
        var midPayFilter = new JobDiscoveryFilterDto(MinSalary: 25000m, MaxSalary: 40000m);
        var midSearch = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: midPayFilter))).Value!;

        var filteredPin = Assert.Single(midSearch.Locations!, l => l.LocationKey == "21.0368:105.7832");
        Assert.Equal(1, filteredPin.JobCount);
        Assert.Equal(2, filteredPin.OpenVacancies);

        var pinDetail = (await locationHandler.HandleAsync(new GetLocationJobsRequest(
            LocationKey: "21.0368:105.7832",
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: midPayFilter))).Value!;

        Assert.Equal(filteredPin.JobCount, pinDetail.JobCount);
        var singlePinJob = Assert.Single(pinDetail.Items);
        Assert.Equal(1L, singlePinJob.Id);

        // 4. Lọc buổi tối (StartTime = 18:00): Job #3 (sáng 3 chỗ + tối 2 chỗ) phải trả đúng 1 ca · 2 chỗ
        var eveningFilter = new JobDiscoveryFilterDto(StartTime: new TimeSpan(18, 0, 0));
        var eveningSearch = (await searchHandler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.AdminArea,
            Filters: eveningFilter))).Value!;

        var job3Pin = Assert.Single(eveningSearch.Locations!, l => l.LocationKey == "21.0185:105.8272");
        Assert.Equal(1, job3Pin.JobCount);
        Assert.Equal(1, job3Pin.OpenShiftCount);
        Assert.Equal(2, job3Pin.OpenVacancies);
    }

    [Fact]
    public async Task Search_ViewportMode_ShouldRejectInvalidOrOversizedBounds_AndFilterStrictlyInsideBox()
    {
        var repo = BuildNuclearDatasetRepository();
        var handler = new SearchJobDiscoveryHandler(repo, new StubCurrentUser(), new FixedClock(FixedNowUtc));

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(new SearchJobDiscoveryRequest(
                GeoMode: JobDiscoveryGeoMode.Viewport,
                Viewport: new ViewportBoundsDto(8.0, 102.0, 23.5, 109.5)))); // Toàn Việt Nam > 350km

        // Khung hẹp chỉ quanh Xuân Thủy (21.0368, 105.7832), không chứa Chùa Bộc (21.0185, 105.8272)
        var res = (await handler.HandleAsync(new SearchJobDiscoveryRequest(
            GeoMode: JobDiscoveryGeoMode.Viewport,
            Viewport: new ViewportBoundsDto(21.0300, 105.7750, 21.0450, 105.7900)))).Value!;

        Assert.Equal(2, res.Totals.JobCount);
        Assert.Equal(1, res.Totals.LocationCount);
        Assert.Equal("21.0368:105.7832", Assert.Single(res.Locations!).LocationKey);
    }

    private static InMemoryDiscoveryRepo BuildNuclearDatasetRepository()
    {
        var recruiter = new Recruiter { Id = "rec-1", CompanyName = "The Coffee House", IsVerified = true };
        var category = new Category { Id = 1, Name = "F&B" };
        var sameTimestamp = FixedNowUtc.AddHours(-3);

        var onsite = new List<Job>
        {
            // #1 & #2 trùng địa điểm 241 Xuân Thủy (21.0368, 105.7832)
            CreateSpecificShiftJob(1, "Barista Xuân Thủy", 32000m, SalaryType.Hourly, 21.03681, 105.78321,
                "241 Xuân Thủy, Phường Dịch Vọng Hậu, Hà Nội", recruiter, category, sameTimestamp,
                [(new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)]),
            CreateRecurringJob(2, "Quản lý ca Xuân Thủy", 8000000m, SalaryType.Monthly, 21.03679, 105.78319,
                "241 Xuân Thủy, Phường Dịch Vọng Hậu, Hà Nội", recruiter, category, sameTimestamp, vacancies: 1),

            // #3 có cả ca sáng (3 chỗ) và ca tối (2 chỗ) tại Chùa Bộc
            CreateSpecificShiftJob(3, "Phục vụ Chùa Bộc", 35000m, SalaryType.Hourly, 21.0185, 105.8272,
                "82 Chùa Bộc, Đống Đa, Hà Nội", recruiter, category, sameTimestamp,
                [(new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0), 3), (new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0), 2)])
        };

        // #4..#12: 9 tin khác nhau tại Hà Nội (cùng CreatedAtUtc để test khóa sắp xếp phụ Id)
        for (var i = 4; i <= 12; i++)
        {
            onsite.Add(CreateSpecificShiftJob(
                id: i,
                title: $"Nhân viên cơ sở #{i}",
                salary: 30000m + (i * 1000m),
                salaryType: SalaryType.Hourly,
                lat: 21.0000 + (i * 0.004),
                lng: 105.8000 + (i * 0.003),
                address: $"Cơ sở {i}, Hà Nội",
                recruiter: recruiter,
                category: category,
                createdAtUtc: sameTimestamp,
                shifts: [(new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0), 2)]));
        }

        // #14: Tin Hà Nội nhưng dính tọa độ fallback cứng TP.HCM của TrackAsia khi thiếu key -> phải bị loại
        onsite.Add(CreateSpecificShiftJob(
            14, "Tin dính Fallback HCMC", 35000m, SalaryType.Hourly, 10.77099, 106.68111,
            "Số 10 Cầu Giấy, Hà Nội", recruiter, category, sameTimestamp,
            [(new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0), 2)]));

        // #15: Tin tọa độ (0,0) -> phải bị loại
        onsite.Add(CreateSpecificShiftJob(
            15, "Tin tọa độ 0,0", 35000m, SalaryType.Hourly, 0, 0,
            "Hà Nội", recruiter, category, sameTimestamp,
            [(new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0), 2)]));

        // #13: Tin Remote -> đếm riêng vào remoteJobCount
        var remote = new Job
        {
            Id = 13,
            RecruiterId = recruiter.Id,
            Recruiter = recruiter,
            CategoryId = category.Id,
            Category = category,
            Title = "Cộng tác viên Content Online",
            Description = "Làm online",
            Address = "Làm việc trực tuyến (Online)",
            Location = Geo.CreatePoint(new Coordinate(105.5253, 21.0134)),
            JobType = JobType.ProjectDeadline,
            IsRemote = true,
            Vacancies = 3,
            Deadline = FixedNowUtc.AddDays(14),
            Salary = 1500000m,
            SalaryType = SalaryType.Project,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = sameTimestamp
        };

        return new InMemoryDiscoveryRepo(onsite, [remote]);
    }

    private static Job CreateSpecificShiftJob(
        long id,
        string title,
        decimal salary,
        SalaryType salaryType,
        double lat,
        double lng,
        string address,
        Recruiter recruiter,
        Category category,
        DateTime createdAtUtc,
        (TimeSpan Start, TimeSpan End, int Vacancies)[] shifts)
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
            JobType = JobType.SpecificShift,
            Salary = salary,
            SalaryType = salaryType,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = createdAtUtc
        };
        var slotId = id * 100;
        job.JobTimeSlots = shifts.Select(s => new JobTimeSlot
        {
            Id = ++slotId,
            JobId = id,
            Job = job,
            WorkDate = Tomorrow,
            StartTime = s.Start,
            EndTime = s.End,
            Vacancies = s.Vacancies
        }).ToList();
        return job;
    }

    private static Job CreateRecurringJob(
        long id,
        string title,
        decimal salary,
        SalaryType salaryType,
        double lat,
        double lng,
        string address,
        Recruiter recruiter,
        Category category,
        DateTime createdAtUtc,
        int vacancies)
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
            JobType = JobType.RecurringParttime,
            Salary = salary,
            SalaryType = salaryType,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = createdAtUtc
        };
        job.RecurringShifts =
        [
            new JobRecurringShift
            {
                Id = id * 100 + 1,
                JobId = id,
                Job = job,
                ShiftName = "Ca tối T4-T6",
                DaysOfWeek = "[3,5]",
                StartTime = new TimeSpan(18, 0, 0),
                EndTime = new TimeSpan(22, 0, 0),
                StartDate = Tomorrow,
                EndDate = Tomorrow.AddDays(30),
                Vacancies = vacancies
            }
        ];
        return job;
    }

    private sealed class InMemoryDiscoveryRepo(IReadOnlyList<Job> onsite, IReadOnlyList<Job> remote) : IJobDiscoveryReadRepository
    {
        public Task<JobDiscoveryQueryCandidates> GetPublicDiscoveryCandidatesAsync(
            JobDiscoveryRepositoryQuery query,
            DateTime nowUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new JobDiscoveryQueryCandidates(onsite, remote));

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new HashSet<long>());
    }

    private sealed class StubCurrentUser : ICurrentUser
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

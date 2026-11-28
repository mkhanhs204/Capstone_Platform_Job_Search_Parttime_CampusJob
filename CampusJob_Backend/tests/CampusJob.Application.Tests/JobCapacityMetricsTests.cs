using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class JobCapacityMetricsTests
{
    private static readonly GeometryFactory GeoFactory = new(new PrecisionModel(), 4326);
    private static readonly DateTime FixedNowUtc = new(2026, 11, 24, 2, 0, 0, DateTimeKind.Utc); // 09:00 VN
    private static readonly DateOnly Tomorrow = new(2026, 11, 25);

    [Fact]
    public void Evaluate_SpecificShift_WithMorningAndEvening_ShouldCountOnlyMatchingEveningSlots_WhenEveningFilterApplied()
    {
        // Arrange: 1 quán · 1 tin · 2 ca (sáng còn 3 chỗ, tối còn 2 chỗ)
        var job = CreateBaseJob(100, JobType.SpecificShift);
        var morningSlot = new JobTimeSlot
        {
            Id = 1,
            JobId = 100,
            Job = job,
            WorkDate = Tomorrow,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            Vacancies = 3
        };
        var eveningSlot = new JobTimeSlot
        {
            Id = 2,
            JobId = 100,
            Job = job,
            WorkDate = Tomorrow,
            StartTime = new TimeSpan(18, 0, 0),
            EndTime = new TimeSpan(22, 0, 0),
            Vacancies = 2
        };
        job.JobTimeSlots = [morningSlot, eveningSlot];

        // Act 1: Không lọc giờ -> 2 ca · 5 chỗ
        var unfiltered = JobCapacityMetrics.Evaluate(job, new JobSearchCriteriaDto(), FixedNowUtc);
        Assert.True(unfiltered.HasOpenTarget);
        Assert.Equal(2, unfiltered.OpenShiftCount);
        Assert.Equal(5, unfiltered.OpenVacancies);
        Assert.Equal(2, unfiltered.AvailableTargetCount);
        Assert.Equal((Tomorrow, new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0)), unfiltered.NextOccurrence);

        // Act 2: Lọc buổi tối (>= 18:00) -> 1 ca · 2 chỗ (BR-JMAP-02)
        var eveningCriteria = new JobSearchCriteriaDto(StartTime: new TimeSpan(18, 0, 0));
        var eveningOnly = JobCapacityMetrics.Evaluate(job, eveningCriteria, FixedNowUtc);
        Assert.True(eveningOnly.HasOpenTarget);
        Assert.Equal(1, eveningOnly.OpenShiftCount);
        Assert.Equal(2, eveningOnly.OpenVacancies);
        Assert.Equal(1, eveningOnly.AvailableTargetCount);
        Assert.Equal((Tomorrow, new TimeSpan(18, 0, 0), new TimeSpan(22, 0, 0)), eveningOnly.NextOccurrence);
    }

    [Fact]
    public void Evaluate_SpecificShift_WhenMorningFullButEveningOpen_ShouldExcludeUnderMorningFilter_AndIncludeUnderEveningFilter()
    {
        var job = CreateBaseJob(101, JobType.SpecificShift);
        var morningSlot = new JobTimeSlot
        {
            Id = 11,
            JobId = 101,
            Job = job,
            WorkDate = Tomorrow,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            Vacancies = 1
        };
        morningSlot.Applications =
        [
            CreateConfirmedApplication(501, job, morningSlot)
        ];

        var eveningSlot = new JobTimeSlot
        {
            Id = 12,
            JobId = 101,
            Job = job,
            WorkDate = Tomorrow,
            StartTime = new TimeSpan(18, 0, 0),
            EndTime = new TimeSpan(22, 0, 0),
            Vacancies = 2
        };
        job.JobTimeSlots = [morningSlot, eveningSlot];

        var morningEval = JobCapacityMetrics.Evaluate(
            job,
            new JobSearchCriteriaDto(StartTime: new TimeSpan(7, 0, 0), EndTime: new TimeSpan(13, 0, 0)),
            FixedNowUtc);
        Assert.False(morningEval.HasOpenTarget);
        Assert.Equal(0, morningEval.OpenShiftCount);
        Assert.Equal(0, morningEval.OpenVacancies);

        var eveningEval = JobCapacityMetrics.Evaluate(
            job,
            new JobSearchCriteriaDto(StartTime: new TimeSpan(18, 0, 0)),
            FixedNowUtc);
        Assert.True(eveningEval.HasOpenTarget);
        Assert.Equal(1, eveningEval.OpenShiftCount);
        Assert.Equal(2, eveningEval.OpenVacancies);
    }

    [Fact]
    public void Evaluate_RecurringParttime_GroupWithThreeWeekdaysAndTwoVacancies_ShouldCountTwoVacanciesNotSix()
    {
        // Nhóm ca định kỳ T2-T4-T6 tuyển 2 người -> 1 nhóm ca · 2 chỗ
        var job = CreateBaseJob(102, JobType.RecurringParttime);
        var group = new JobRecurringShift
        {
            Id = 21,
            JobId = 102,
            Job = job,
            ShiftName = "Ca tối T2-T4-T6",
            DaysOfWeek = "[1,3,5]",
            StartTime = new TimeSpan(18, 0, 0),
            EndTime = new TimeSpan(22, 0, 0),
            StartDate = new DateOnly(2026, 11, 25),
            EndDate = new DateOnly(2026, 12, 31),
            Vacancies = 2
        };
        job.RecurringShifts = [group];

        var eval = JobCapacityMetrics.Evaluate(job, new JobSearchCriteriaDto(), FixedNowUtc);
        Assert.True(eval.HasOpenTarget);
        Assert.Equal(1, eval.OpenShiftCount);
        Assert.Equal(2, eval.OpenVacancies);
        Assert.Equal(1, eval.AvailableTargetCount);

        // Lọc vào Thứ Năm 2026-11-26 (nằm trong khoảng ngày nhưng không thuộc [1,3,5]) -> không khớp
        var thursdayEval = JobCapacityMetrics.Evaluate(
            job,
            new JobSearchCriteriaDto(WorkDate: new DateOnly(2026, 11, 26)),
            FixedNowUtc);
        Assert.False(thursdayEval.HasOpenTarget);
        Assert.Equal(0, thursdayEval.OpenVacancies);
    }

    [Fact]
    public void Evaluate_ProjectDeadline_ShouldReturnRemainingVacanciesWithoutScheduleFilter_AndZeroWhenScheduleFilterApplied()
    {
        var job = CreateBaseJob(103, JobType.ProjectDeadline);
        job.Vacancies = 4;
        job.Deadline = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);
        job.Applications =
        [
            CreateConfirmedApplication(601, job, null)
        ];

        var noScheduleEval = JobCapacityMetrics.Evaluate(job, new JobSearchCriteriaDto(), FixedNowUtc);
        Assert.True(noScheduleEval.HasOpenTarget);
        Assert.Equal(0, noScheduleEval.OpenShiftCount);
        Assert.Equal(3, noScheduleEval.OpenVacancies);
        Assert.Equal(3, noScheduleEval.AvailableTargetCount);

        var withHourFilter = JobCapacityMetrics.Evaluate(
            job,
            new JobSearchCriteriaDto(StartTime: new TimeSpan(18, 0, 0)),
            FixedNowUtc);
        Assert.False(withHourFilter.HasOpenTarget);
        Assert.Equal(0, withHourFilter.OpenVacancies);
    }

    private static ApplicationEntity CreateConfirmedApplication(long id, Job job, JobTimeSlot? slot)
    {
        var app = new ApplicationEntity
        {
            Id = id,
            JobId = job.Id,
            Job = job,
            JobTimeSlotId = slot?.Id,
            JobTimeSlot = slot,
            OfferedAtUtc = FixedNowUtc.AddHours(-2),
            OfferExpiresAtUtc = FixedNowUtc.AddHours(6)
        };
        app.ChangeStatus(ApplicationStatus.Offered, FixedNowUtc.AddHours(-2));
        app.ChangeStatus(ApplicationStatus.Confirmed, FixedNowUtc.AddHours(-1));
        return app;
    }

    private static Job CreateBaseJob(long id, JobType jobType) => new()
    {
        Id = id,
        Title = $"Job {id}",
        Address = "241 Xuân Thủy, Cầu Giấy, Hà Nội",
        Location = GeoFactory.CreatePoint(new Coordinate(105.7832, 21.0368)),
        JobType = jobType,
        Salary = 35000m,
        SalaryType = SalaryType.Hourly,
        Status = JobStatus.Open,
        AiModerationStatus = JobAiModerationStatus.Approved,
        ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
        Vacancies = 2,
        CreatedAtUtc = FixedNowUtc.AddDays(-1)
    };
}

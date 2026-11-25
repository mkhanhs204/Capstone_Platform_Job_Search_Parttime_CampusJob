using System.Text.Json;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests.Matching;

public class SpecificBusyDateMatchingTests
{
    [Fact]
    public void OverlapsBusyDate_AllDayBusy0000To2359_BlocksSpecificShiftOnSameDate()
    {
        var workDate = new DateOnly(2026, 12, 10);
        var target = new JobApplication
        {
            Job = new Job { JobType = JobType.SpecificShift },
            JobTimeSlot = new JobTimeSlot
            {
                WorkDate = workDate,
                StartTime = new TimeSpan(14, 0, 0),
                EndTime = new TimeSpan(18, 0, 0)
            }
        };

        var overlaps = ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            workDate,
            TimeSpan.Zero,
            new TimeSpan(23, 59, 0));

        Assert.True(overlaps);
    }

    [Fact]
    public void OverlapsBusyDate_ShortUnderOneHourBusyDate_BlocksOverlappingShift()
    {
        var workDate = new DateOnly(2026, 12, 11);
        var target = new JobApplication
        {
            Job = new Job { JobType = JobType.SpecificShift },
            JobTimeSlot = new JobTimeSlot
            {
                WorkDate = workDate,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0)
            }
        };

        // 30-minute busy slot (previously ignored by ShiftTimeRules.IsValidShift < 1h check)
        Assert.True(ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            workDate,
            new TimeSpan(9, 0, 0),
            new TimeSpan(9, 30, 0)));

        // Non-overlapping 30-minute busy slot after shift
        Assert.False(ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            workDate,
            new TimeSpan(12, 0, 0),
            new TimeSpan(12, 30, 0)));
    }

    [Fact]
    public void OverlapsBusyDate_OverTenHourBusyDate_BlocksShiftInsideRange()
    {
        var workDate = new DateOnly(2026, 12, 12);
        var target = new JobApplication
        {
            Job = new Job { JobType = JobType.SpecificShift },
            JobTimeSlot = new JobTimeSlot
            {
                WorkDate = workDate,
                StartTime = new TimeSpan(15, 0, 0),
                EndTime = new TimeSpan(19, 0, 0)
            }
        };

        // 13-hour busy range (previously ignored by ShiftTimeRules.IsValidShift > 10h check)
        Assert.True(ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            workDate,
            new TimeSpan(7, 0, 0),
            new TimeSpan(20, 0, 0)));
    }

    [Fact]
    public void OverlapsBusyDate_OvernightShift_BlocksWhenNextDayAllDayBusy()
    {
        var friday = new DateOnly(2026, 12, 11); // Friday
        var saturday = friday.AddDays(1);        // Saturday
        var target = new JobApplication
        {
            Job = new Job { JobType = JobType.SpecificShift },
            JobTimeSlot = new JobTimeSlot
            {
                WorkDate = friday,
                StartTime = new TimeSpan(22, 0, 0),
                EndTime = new TimeSpan(6, 0, 0)
            }
        };

        // Busy on Saturday 00:00–23:59 overlaps Friday 22:00 -> Saturday 06:00
        Assert.True(ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            saturday,
            TimeSpan.Zero,
            new TimeSpan(23, 59, 0)));

        // Busy on Saturday 07:00–23:59 does NOT overlap Friday 22:00 -> Saturday 06:00
        Assert.False(ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            saturday,
            new TimeSpan(7, 0, 0),
            new TimeSpan(23, 59, 0)));
    }

    [Fact]
    public void OverlapsBusyDate_RecurringParttime_BlocksWhenAllDayBusyHitsMatchingWeekday()
    {
        // 2026-12-07 is Monday (1), 2026-12-09 is Wednesday (3)
        var target = new JobApplication
        {
            Job = new Job { JobType = JobType.RecurringParttime },
            JobRecurringShift = new JobRecurringShift
            {
                StartDate = new DateOnly(2026, 12, 7),
                EndDate = new DateOnly(2026, 12, 20),
                DaysOfWeek = JsonSerializer.Serialize(new[] { 1, 3 }),
                StartTime = new TimeSpan(18, 0, 0),
                EndTime = new TimeSpan(22, 0, 0)
            }
        };

        // Busy all day on Wednesday 2026-12-09 -> overlaps
        Assert.True(ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            new DateOnly(2026, 12, 9),
            TimeSpan.Zero,
            new TimeSpan(23, 59, 0)));

        // Busy all day on Tuesday 2026-12-08 (not in DaysOfWeek) -> no overlap
        Assert.False(ApplicationWorkSchedule.OverlapsBusyDate(
            target,
            new DateOnly(2026, 12, 8),
            TimeSpan.Zero,
            new TimeSpan(23, 59, 0)));
    }
}

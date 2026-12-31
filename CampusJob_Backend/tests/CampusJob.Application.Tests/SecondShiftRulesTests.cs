using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class SecondShiftRulesTests
{
    private static readonly DateOnly Monday = new(2026, 12, 28);

    private static ShiftOccurrence Shift(int startHour, int startMinute, int endHour, int endMinute = 0) =>
        SecondShiftRules.ToOccurrence(Monday, new(startHour, startMinute, 0), new(endHour, endMinute, 0));

    [Theory]
    [InlineData(40, 25, 15, 0)]
    [InlineData(39, 25, 15, -1)]
    [InlineData(0, 0, 0, 0)]
    public void SlackIsGapMinusTravelMinusRest(int startMinute, int travel, int rest, int expected)
    {
        var first = Shift(13, 0, 17);
        var second = Shift(17, startMinute, 21);
        Assert.True(SecondShiftRules.IsAfterFirst(first, second));
        Assert.Equal(expected, SecondShiftRules.DirectSlackMinutes(first, second, travel, rest));
    }

    [Fact]
    public void AnOvernightFirstShiftHasNoSecondShift()
    {
        var first = Shift(22, 0, 2);
        Assert.False(SecondShiftRules.IsAfterFirst(first, Shift(23, 0, 3)));
        Assert.False(SecondShiftRules.IsAfterFirst(first, SecondShiftRules.ToOccurrence(Monday.AddDays(1), new(8, 0, 0), new(12, 0, 0))));
    }

    [Theory]
    [InlineData("00:00", 1)]
    [InlineData("06:00", 1)]
    [InlineData("06:01", 0)]
    [InlineData("22:30", 0)]
    public void EarlyHomeByTimesMeanTheNextDay(string time, int dayOffset)
    {
        var homeBy = TimeSpan.Parse(time);
        Assert.Equal(Monday.AddDays(dayOffset).ToDateTime(TimeOnly.MinValue).Add(homeBy), SecondShiftRules.ResolveHomeBy(Monday, homeBy));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(15, true)]
    [InlineData(30, true)]
    [InlineData(60, true)]
    [InlineData(10, false)]
    public void OnlyTheFourRestChoicesAreAllowed(int minutes, bool allowed) =>
        Assert.Equal(allowed, SecondShiftRules.IsAllowedRest(minutes));

    [Fact]
    public void AnOvernightWeeklyBusySlotOnMondayConflictsWithTuesdayEarlyShift()
    {
        var calendar = new SeekerCalendar([], [Weekly(ScheduleDay.Monday, 22, 2)], []);
        var tuesday = Monday.AddDays(1);

        Assert.True(calendar.ConflictsWithWeekly(Target(tuesday, 1, 5), tuesday, tuesday));
        var block = Assert.Single(calendar.BusyBlocks(tuesday));
        Assert.Equal(tuesday.ToDateTime(new(2, 0)), block.End);
    }

    [Fact]
    public void SundayIsIsoDaySevenAndTouchingBlocksAreMerged()
    {
        var sunday = Monday.AddDays(6);
        var calendar = new SeekerCalendar([],
            [Weekly(ScheduleDay.Sunday, 14, 15), Weekly(ScheduleDay.Sunday, 15, 16)],
            [new JobSeekerSpecificBusyDate { BusyDate = sunday, TimeSlot = new TimeSlot { StartTime = new(18, 0, 0), EndTime = new(19, 0, 0) } }]);

        Assert.True(calendar.ConflictsWithWeekly(Target(sunday, 14, 18), sunday, sunday));
        Assert.Equal(
            [(sunday.ToDateTime(new(14, 0)), sunday.ToDateTime(new(16, 0))), (sunday.ToDateTime(new(18, 0)), sunday.ToDateTime(new(19, 0)))],
            calendar.BusyBlocks(sunday));
        Assert.Empty(calendar.BusyBlocks(Monday));
    }

    private static JobSeekerSchedule Weekly(ScheduleDay day, int start, int end) => new()
    {
        DayOfWeek = day,
        JobSeekerBusySlots = [new JobSeekerBusySlot { TimeSlot = new TimeSlot { StartTime = TimeSpan.FromHours(start), EndTime = TimeSpan.FromHours(end) } }]
    };

    private static JobApplication Target(DateOnly date, int start, int end) => new()
    {
        Job = new Job { JobType = JobType.SpecificShift },
        JobTimeSlot = new JobTimeSlot { WorkDate = date, StartTime = TimeSpan.FromHours(start), EndTime = TimeSpan.FromHours(end) }
    };
}

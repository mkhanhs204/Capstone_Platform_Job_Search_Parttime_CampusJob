using System;

namespace CampusJob.Domain.Rules;

/// <summary>
/// Domain rules for work shift times, including support for night shifts (22:00 - 06:00)
/// and cross-midnight / overnight shifts (where EndTime &lt; StartTime and the shift ends on WorkDate + 1 day).
/// </summary>
public static class ShiftTimeRules
{
    public static readonly TimeSpan MinShiftDuration = TimeSpan.FromHours(1);
    public static readonly TimeSpan MaxShiftDuration = TimeSpan.FromHours(10);
    public static readonly TimeSpan NightWindowStart = TimeSpan.FromHours(22);
    public static readonly TimeSpan NightWindowEnd = TimeSpan.FromHours(6);

    /// <summary>
    /// Returns true if both StartTime and EndTime are within valid 24-hour clock bounds and are not identical.
    /// </summary>
    public static bool IsValidTimeBounds(TimeSpan startTime, TimeSpan endTime)
        => startTime >= TimeSpan.Zero && startTime < TimeSpan.FromHours(24)
           && endTime >= TimeSpan.Zero && endTime <= TimeSpan.FromHours(24)
           && startTime != endTime;

    public static bool IsValidShift(DateOnly date, TimeSpan start, TimeSpan end) =>
        date != DateOnly.MinValue && date != DateOnly.MaxValue && IsValidTimeBounds(start, end)
        && GetShiftDuration(start, end) >= MinShiftDuration && GetShiftDuration(start, end) <= MaxShiftDuration;

    /// <summary>
    /// Returns true when the shift crosses midnight into the next calendar day (EndTime &lt;= StartTime).
    /// </summary>
    public static bool IsOvernightShift(TimeSpan startTime, TimeSpan endTime)
        => endTime <= startTime;

    /// <summary>
    /// Returns true when the shift touches the Vietnam Labor Code (Art. 106) night-work window (22:00 - 06:00).
    /// </summary>
    public static bool IsNightShift(TimeSpan startTime, TimeSpan endTime)
        => IsOvernightShift(startTime, endTime)
           || startTime >= NightWindowStart
           || endTime > NightWindowStart
           || startTime < NightWindowEnd;

    /// <summary>
    /// Computes the calendar date on which the shift ends (WorkDate for same-day shifts, WorkDate + 1 day for overnight shifts).
    /// </summary>
    public static DateOnly GetShiftEndDate(DateOnly workDate, TimeSpan startTime, TimeSpan endTime)
        => IsOvernightShift(startTime, endTime)
            ? workDate.AddDays(1)
            : workDate;

    /// <summary>
    /// Calculates the total duration of a shift, accounting for cross-midnight shifts.
    /// </summary>
    public static TimeSpan GetShiftDuration(TimeSpan startTime, TimeSpan endTime)
        => endTime > startTime
            ? endTime - startTime
            : (TimeSpan.FromHours(24) - startTime) + endTime;

    /// <summary>
    /// Returns the local [Start, End) DateTime interval for a shift.
    /// </summary>
    public static (DateTime LocalStart, DateTime LocalEnd) GetLocalShiftInterval(
        DateOnly workDate,
        TimeSpan startTime,
        TimeSpan endTime)
    {
        var endDate = GetShiftEndDate(workDate, startTime, endTime);
        var localStart = workDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(startTime);
        var localEnd = endDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(endTime);
        return (localStart, localEnd);
    }

    /// <summary>
    /// Determines whether two shifts overlap in time, including when an overnight shift on day D spills into morning on day D+1.
    /// </summary>
    public static bool DoShiftsOverlap(
        DateOnly dateA,
        TimeSpan startA,
        TimeSpan endA,
        DateOnly dateB,
        TimeSpan startB,
        TimeSpan endB)
    {
        if (!IsValidShift(dateA, startA, endA) || !IsValidShift(dateB, startB, endB)) return false;
        var (startLocalA, endLocalA) = GetLocalShiftInterval(dateA, startA, endA);
        var (startLocalB, endLocalB) = GetLocalShiftInterval(dateB, startB, endB);
        return startLocalA < endLocalB && startLocalB < endLocalA;
    }

    /// <summary>
    /// Determines whether two intraday or overnight time ranges overlap on the same reference weekday.
    /// </summary>
    public static bool DoTimesOverlap(TimeSpan startA, TimeSpan endA, TimeSpan startB, TimeSpan endB)
    {
        var refDate = new DateOnly(2026, 1, 5); // A Monday
        return DoShiftsOverlap(refDate, startA, endA, refDate, startB, endB);
    }
}

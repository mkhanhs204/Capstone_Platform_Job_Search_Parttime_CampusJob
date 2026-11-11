using System;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Common.Time;

/// <summary>
/// Converts work shift dates and times between Vietnam local time (UTC+7) and UTC.
/// </summary>
public static class VietnamTimeHelper
{
    private static readonly TimeSpan VietnamUtcOffset = TimeSpan.FromHours(7);

    // Quy doi (WorkDate + StartTime) tu gio Viet Nam (UTC+7) sang UTC
    public static DateTime GetShiftStartUtc(JobTimeSlot shift)
        => GetShiftStartUtc(shift.WorkDate, shift.StartTime);

    public static DateTime GetShiftStartUtc(JobRecurringShift shift)
        => GetShiftStartUtc(shift.StartDate, shift.StartTime);

    public static DateTime GetShiftStartUtc(DateOnly workDate, TimeSpan startTime)
    {
        var localStart = workDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(startTime);
        return DateTime.SpecifyKind(localStart - VietnamUtcOffset, DateTimeKind.Utc);
    }

    // Quy doi (WorkDate + EndTime) tu gio Viet Nam (UTC+7) sang UTC (ho tro ca qua dem ket thuc vao WorkDate + 1 ngay)
    public static DateTime GetShiftEndUtc(JobTimeSlot shift)
        => GetShiftEndUtc(shift.WorkDate, shift.StartTime, shift.EndTime);

    public static DateTime GetShiftEndUtc(JobRecurringShift shift)
        => GetShiftEndUtc(shift.EndDate, shift.StartTime, shift.EndTime);

    public static DateTime GetShiftEndUtc(DateOnly workDate, TimeSpan startTime, TimeSpan endTime)
    {
        var endDate = ShiftTimeRules.GetShiftEndDate(workDate, startTime, endTime);
        var localEnd = endDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(endTime);
        return DateTime.SpecifyKind(localEnd - VietnamUtcOffset, DateTimeKind.Utc);
    }

    public static (DateTime StartUtc, DateTime EndUtc) GetShiftIntervalUtc(DateOnly workDate,TimeSpan startTime,TimeSpan endTime)
        => (GetShiftStartUtc(workDate, startTime), GetShiftEndUtc(workDate, startTime, endTime));
}

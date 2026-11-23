using System;
using System.Text.Json;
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

    public static DateTime ToVietnamTime(DateTime utc) =>
        DateTime.SpecifyKind(utc.Add(VietnamUtcOffset), DateTimeKind.Unspecified);

    public static DateTime GetShiftStartUtc(DateOnly workDate, TimeSpan startTime)
    {
        var localStart = workDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(startTime);
        return DateTime.SpecifyKind(localStart - VietnamUtcOffset, DateTimeKind.Utc);
    }

    // Quy doi (WorkDate + EndTime) tu gio Viet Nam (UTC+7) sang UTC (ho tro ca qua dem ket thuc vao WorkDate + 1 ngay)
    public static DateTime GetShiftEndUtc(JobTimeSlot shift)
        => GetShiftEndUtc(shift.WorkDate, shift.StartTime, shift.EndTime);

    public static (DateTime StartUtc, DateTime EndUtc)? GetRecurringShiftWindowUtc(JobRecurringShift shift)
    {
        var dates = GetRecurringWorkDates(shift.StartDate, shift.EndDate, shift.DaysOfWeek);
        if (dates is not { } workDates)
            return null;

        return (GetShiftStartUtc(workDates.First, shift.StartTime),
            GetShiftEndUtc(workDates.Last, shift.StartTime, shift.EndTime));
    }

    public static DateTime? GetRecurringFirstShiftEndUtc(JobRecurringShift shift)
    {
        var dates = GetRecurringWorkDates(shift.StartDate, shift.EndDate, shift.DaysOfWeek);
        return dates is { } workDates
            ? GetShiftEndUtc(workDates.First, shift.StartTime, shift.EndTime)
            : null;
    }

    public static (DateOnly First, DateOnly Last)? GetRecurringWorkDates(DateOnly startDate, DateOnly endDate, string? daysOfWeek)
    {
        if (endDate < startDate || string.IsNullOrWhiteSpace(daysOfWeek))
            return null;

        var selected = new bool[7];
        try
        {
            using var document = JsonDocument.Parse(daysOfWeek);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return null;
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out var day) || day is < 1 or > 7)
                    return null;
                selected[day % 7] = true;
            }
        }
        catch (JsonException)
        {
            return null;
        }

        DateOnly? first = null;
        DateOnly? last = null;
        var maxOffset = Math.Min(6, endDate.DayNumber - startDate.DayNumber);
        for (var offset = 0; offset <= maxOffset; offset++)
        {
            var fromStart = startDate.AddDays(offset);
            var fromEnd = endDate.AddDays(-offset);
            if (!first.HasValue && selected[(int)fromStart.DayOfWeek]) first = fromStart;
            if (!last.HasValue && selected[(int)fromEnd.DayOfWeek]) last = fromEnd;
            if (first.HasValue && last.HasValue) return (first.Value, last.Value);
        }

        return null;
    }

    public static DateTime GetShiftEndUtc(DateOnly workDate, TimeSpan startTime, TimeSpan endTime)
    {
        var endDate = ShiftTimeRules.GetShiftEndDate(workDate, startTime, endTime);
        var localEnd = endDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(endTime);
        return DateTime.SpecifyKind(localEnd - VietnamUtcOffset, DateTimeKind.Utc);
    }

    public static (DateTime StartUtc, DateTime EndUtc) GetShiftIntervalUtc(DateOnly workDate,TimeSpan startTime,TimeSpan endTime)
        => (GetShiftStartUtc(workDate, startTime), GetShiftEndUtc(workDate, startTime, endTime));
}

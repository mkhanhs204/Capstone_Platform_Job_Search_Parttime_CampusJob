using System.Text.Json;
using CampusJob.Application.Common.Time;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Applications;

/// <summary>Reads exact work occurrences without creating one database row per recurring date.</summary>
public static class ApplicationWorkSchedule
{
    public static JobType GetJobType(JobApplication application) => application.Job?.JobType
        ?? (application.JobRecurringShift is not null || application.JobRecurringShiftId.HasValue
            ? JobType.RecurringParttime : JobType.SpecificShift);

    public static (DateTime StartUtc, DateTime EndUtc)? GetWindowUtc(JobApplication application)
    {
        var pattern = Pattern(application);
        if (pattern is null) return null;
        var first = FindWorkDate(pattern, false);
        var last = FindWorkDate(pattern, true);
        if (!first.HasValue || !last.HasValue) return null;
        try
        {
            return (VietnamTimeHelper.GetShiftStartUtc(first.Value, pattern.Start),
                VietnamTimeHelper.GetShiftEndUtc(last.Value, pattern.Start, pattern.End));
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public static bool Overlaps(JobApplication first, JobApplication second)
    {
        var a = Pattern(first);
        var b = Pattern(second);
        if (a is null || b is null) return false; // Projects have no fixed working hours.

        // Each window is at most one day. Check same-day and neighboring-day starts so
        // overnight work is included. Weekday patterns repeat every seven days.
        for (var offset = -1; offset <= 1; offset++)
        {
            var minimum = Math.Max(a.From.DayNumber, b.From.DayNumber - offset);
            var maximum = Math.Min(a.To.DayNumber, b.To.DayNumber - offset);
            if (minimum > maximum) continue;
            for (var dayNumber = minimum; dayNumber <= Math.Min(maximum, minimum + 6); dayNumber++)
            {
                var dateA = DateOnly.FromDayNumber(dayNumber);
                var dateB = DateOnly.FromDayNumber(dayNumber + offset);
                if (!a.Days.Contains(dateA.DayOfWeek) || !b.Days.Contains(dateB.DayOfWeek)) continue;
                var (startA, endA) = ShiftTimeRules.GetLocalShiftInterval(dateA, a.Start, a.End);
                var (startB, endB) = ShiftTimeRules.GetLocalShiftInterval(dateB, b.Start, b.End);
                if (startA < endB && startB < endA) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Kiểm tra một ca làm việc (SpecificShift hoặc RecurringParttime) có trùng với ngày bận đột xuất hay không.
    /// Không áp dụng giới hạn thời lượng 1–10h của ShiftTimeRules vì ngày bận hợp lệ có thể ngắn hơn 1h hoặc cả ngày (00:00–23:59).
    /// </summary>
    public static bool OverlapsBusyDate(JobApplication target, DateOnly busyDate, TimeSpan busyStart, TimeSpan busyEnd)
    {
        var pattern = Pattern(target);
        if (pattern is null) return false;
        if (busyDate == DateOnly.MinValue || busyDate == DateOnly.MaxValue) return false;
        if (busyStart < TimeSpan.Zero || busyStart >= TimeSpan.FromHours(24)) return false;
        if (busyEnd < TimeSpan.Zero || busyEnd > TimeSpan.FromHours(24)) return false;
        if (busyStart == busyEnd) return false;

        var busyStartLocal = busyDate.ToDateTime(TimeOnly.FromTimeSpan(busyStart));
        DateTime busyEndLocal;
        if (busyEnd == TimeSpan.FromHours(24))
        {
            busyEndLocal = busyDate.ToDateTime(TimeOnly.MinValue).AddDays(1);
        }
        else if (busyEnd > busyStart)
        {
            busyEndLocal = busyDate.ToDateTime(TimeOnly.FromTimeSpan(busyEnd));
        }
        else
        {
            // Hỗ trợ cả khoảng bận qua đêm nếu có
            busyEndLocal = busyDate.AddDays(1).ToDateTime(TimeOnly.FromTimeSpan(busyEnd));
        }

        // Kiểm tra ngày trước, cùng ngày và ngày sau để bao phủ ca làm việc qua đêm (cross-midnight)
        for (var offset = -1; offset <= 1; offset++)
        {
            var candidateDayNumber = busyDate.DayNumber + offset;
            if (candidateDayNumber < pattern.From.DayNumber || candidateDayNumber > pattern.To.DayNumber)
                continue;

            var candidateDate = DateOnly.FromDayNumber(candidateDayNumber);
            if (!pattern.Days.Contains(candidateDate.DayOfWeek))
                continue;

            var (shiftStartLocal, shiftEndLocal) = ShiftTimeRules.GetLocalShiftInterval(candidateDate, pattern.Start, pattern.End);
            if (shiftStartLocal < busyEndLocal && busyStartLocal < shiftEndLocal)
                return true;
        }

        return false;
    }

    public static IReadOnlyList<int> GetRecurringDays(JobApplication application)
    {
        var pattern = Pattern(application);
        return GetJobType(application) == JobType.RecurringParttime && pattern is not null
            ? pattern.Days.Select(day => day == DayOfWeek.Sunday ? 7 : (int)day).Order().ToArray()
            : Array.Empty<int>();
    }

    private sealed record WorkPattern(DateOnly From, DateOnly To, TimeSpan Start, TimeSpan End,
        HashSet<DayOfWeek> Days);

    private static WorkPattern? Pattern(JobApplication application)
    {
        switch (GetJobType(application))
        {
            case JobType.SpecificShift:
                var shift = application.JobTimeSlot;
                if (application.JobRecurringShiftId.HasValue || application.JobRecurringShift is not null ||
                    shift is null || !ShiftTimeRules.IsValidShift(shift.WorkDate, shift.StartTime, shift.EndTime)) return null;
                return new(shift.WorkDate, shift.WorkDate, shift.StartTime, shift.EndTime, [shift.WorkDate.DayOfWeek]);
            case JobType.RecurringParttime:
                var recurring = application.JobRecurringShift;
                if (application.JobTimeSlotId.HasValue || application.JobTimeSlot is not null || recurring is null ||
                    recurring.StartDate == DateOnly.MinValue || recurring.EndDate == DateOnly.MaxValue ||
                    recurring.EndDate < recurring.StartDate || !ShiftTimeRules.IsValidTimeBounds(recurring.StartTime, recurring.EndTime) ||
                    VietnamTimeHelper.GetRecurringWorkDates(recurring.StartDate, recurring.EndDate, recurring.DaysOfWeek) is null) return null;
                var days = JsonSerializer.Deserialize<int[]>(recurring.DaysOfWeek)!;
                return new(recurring.StartDate, recurring.EndDate, recurring.StartTime, recurring.EndTime,
                    days.Select(day => (DayOfWeek)(day % 7)).ToHashSet());
            default:
                return null;
        }
    }

    private static DateOnly? FindWorkDate(WorkPattern pattern, bool fromEnd)
    {
        var limit = Math.Min(6, pattern.To.DayNumber - pattern.From.DayNumber);
        for (var offset = 0; offset <= limit; offset++)
        {
            var date = fromEnd ? pattern.To.AddDays(-offset) : pattern.From.AddDays(offset);
            if (pattern.Days.Contains(date.DayOfWeek)) return date;
        }
        return null;
    }
}

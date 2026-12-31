using System.Text.Json;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Journeys.SecondShift;

/// <summary>Ảnh chụp chỉ đọc các đơn và lịch bận của ứng viên. Không ghi gì vào chức năng lịch.</summary>
public sealed record SeekerCalendar(
    IReadOnlyList<JobApplication> Applications,
    IReadOnlyList<JobSeekerSchedule> Weekly,
    IReadOnlyList<JobSeekerSpecificBusyDate> SpecificDates)
{
    /// <summary>Tính mọi trạng thái vì hệ thống không cho ứng tuyển lại đúng ca đó.</summary>
    public bool HasApplied(long jobId, long? slotId, long? recurringId) =>
        Applications.Any(row => row.JobId == jobId && row.JobTimeSlotId == slotId && row.JobRecurringShiftId == recurringId);

    public bool ConflictsWithConfirmed(JobApplication target, JobApplication? except) =>
        Confirmed(except).Any(row => ApplicationWorkSchedule.Overlaps(target, row));

    /// <summary>Cùng cách làm với MatchingCoordinator.WeeklyConflict: mỗi khoảng bận tuần là một ca giả hằng tuần.</summary>
    public bool ConflictsWithWeekly(JobApplication target, DateOnly from, DateOnly to) =>
        Weekly.Any(day => day.JobSeekerBusySlots.Any(busy => busy.TimeSlot is not null &&
            ApplicationWorkSchedule.Overlaps(target, new JobApplication
            {
                Job = new Job { JobType = JobType.RecurringParttime },
                JobRecurringShift = new JobRecurringShift
                {
                    StartDate = from.AddDays(-1),
                    EndDate = to.AddDays(1),
                    DaysOfWeek = JsonSerializer.Serialize(new[] { (int)day.DayOfWeek + 1 }),
                    StartTime = busy.TimeSlot.StartTime,
                    EndTime = busy.TimeSlot.EndTime
                }
            })));

    public IReadOnlyList<DateOnly> SpecificDatesHit(JobApplication target) =>
        SpecificDates
            .Where(row => row.TimeSlot is not null &&
                ApplicationWorkSchedule.OverlapsBusyDate(target, row.BusyDate, row.TimeSlot.StartTime, row.TimeSlot.EndTime))
            .Select(row => row.BusyDate)
            .Distinct()
            .Order()
            .ToArray();

    /// <summary>Số ca đã xác nhận bắt đầu trong ngày, không tính dự án.</summary>
    public int ConfirmedShiftsOn(DateOnly date, JobApplication? except) =>
        Confirmed(except).Count(row => StartsOn(row, date));

    /// <summary>Các khoảng bận chạm vào ngày, đã gộp khoảng chồng hoặc liền nhau.</summary>
    public IReadOnlyList<(DateTime Start, DateTime End)> BusyBlocks(DateOnly date, bool includeSpecificDates = true)
    {
        var dayStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var dayEnd = dayStart.AddDays(1);
        var blocks = new List<(DateTime Start, DateTime End)>();

        // Ngày hôm trước để bắt khoảng bận qua đêm.
        foreach (var day in new[] { date.AddDays(-1), date })
        {
            var isoDay = JourneyShiftEvaluator.ToIsoDayOfWeek(day);
            var slots = Weekly.Where(row => (int)row.DayOfWeek + 1 == isoDay)
                .SelectMany(row => row.JobSeekerBusySlots)
                .Select(row => row.TimeSlot)
                .Concat(SpecificDates.Where(row => includeSpecificDates && row.BusyDate == day).Select(row => row.TimeSlot));

            foreach (var slot in slots)
            {
                if (slot is null || slot.StartTime == slot.EndTime) continue;
                var start = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(slot.StartTime);
                var end = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(slot.EndTime);
                if (end <= start) end = end.AddDays(1);
                if (end > dayStart && start < dayEnd) blocks.Add((start, end));
            }
        }

        var merged = new List<(DateTime Start, DateTime End)>();
        foreach (var block in blocks.OrderBy(row => row.Start).ThenBy(row => row.End))
        {
            if (merged.Count > 0 && block.Start <= merged[^1].End)
                merged[^1] = (merged[^1].Start, block.End > merged[^1].End ? block.End : merged[^1].End);
            else
                merged.Add(block);
        }

        return merged;
    }

    private IEnumerable<JobApplication> Confirmed(JobApplication? except) =>
        Applications.Where(row => row.Status == ApplicationStatus.Confirmed &&
            (except is null || row.JobId != except.JobId || row.JobTimeSlotId != except.JobTimeSlotId ||
                row.JobRecurringShiftId != except.JobRecurringShiftId));

    private static bool StartsOn(JobApplication row, DateOnly date) => ApplicationWorkSchedule.GetJobType(row) switch
    {
        JobType.SpecificShift => row.JobTimeSlot?.WorkDate == date,
        JobType.RecurringParttime => row.JobRecurringShift is { } group &&
            date >= group.StartDate && date <= group.EndDate &&
            JourneyShiftEvaluator.ParseCommittedIsoDays(group.DaysOfWeek).Contains(JourneyShiftEvaluator.ToIsoDayOfWeek(date)),
        _ => false
    };
}

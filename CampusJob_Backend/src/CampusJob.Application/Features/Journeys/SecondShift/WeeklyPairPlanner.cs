using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Journeys.SecondShift;

/// <summary>Một thứ có ca 2, kèm ca 1 nếu thứ đó có cả hai.</summary>
public sealed record PairDay(
    int IsoDay,
    DateOnly SampleDate,
    ShiftOccurrence? First,
    ShiftOccurrence Second,
    (DateTime Start, DateTime End)? BusyBetween);

/// <summary>Ghép hai ca theo từng thứ (BR-JNY-36, 37, 39). Hàm thuần, không đọc dữ liệu.</summary>
public static class WeeklyPairPlanner
{
    public const int MaxDays = 400;

    public static IReadOnlyList<PairDay> Build(
        JobApplication first, JobApplication second, DateOnly today, SeekerCalendar? calendar)
    {
        // Ca 2 hằng tuần thì lịch bận đột xuất chỉ để cảnh báo, không đặt câu hỏi cho cả thứ đó.
        var weekly = ApplicationWorkSchedule.GetJobType(second) == JobType.RecurringParttime;
        var days = new List<PairDay>();

        foreach (var date in Occurrences(second, today).GroupBy(date => JourneyShiftEvaluator.ToIsoDayOfWeek(date))
                     .Select(group =>
                     {
                         var shared = group.Where(date => Runs(first, date)).Take(1).ToArray();
                         return shared.Length > 0 ? shared[0] : group.First();
                     })
                     .OrderBy(date => JourneyShiftEvaluator.ToIsoDayOfWeek(date)))
        {
            var secondOccurrence = OccurrenceOn(second, date);
            var firstOccurrence = Runs(first, date) ? OccurrenceOn(first, date) : null;
            days.Add(new PairDay(
                JourneyShiftEvaluator.ToIsoDayOfWeek(date),
                date,
                firstOccurrence,
                secondOccurrence,
                firstOccurrence is null || calendar is null
                    ? null
                    : BusyBetween(calendar.BusyBlocks(date, includeSpecificDates: !weekly), firstOccurrence, secondOccurrence)));
        }

        return days;
    }

    /// <summary>Các buổi của một ca từ một ngày trở đi, tối đa <see cref="MaxDays"/> ngày.</summary>
    public static IEnumerable<DateOnly> Occurrences(JobApplication shift, DateOnly from)
    {
        if (ApplicationWorkSchedule.GetJobType(shift) == JobType.SpecificShift)
        {
            if (shift.JobTimeSlot is { } slot && slot.WorkDate >= from) yield return slot.WorkDate;
            yield break;
        }

        if (shift.JobRecurringShift is not { } group) yield break;
        var date = group.StartDate > from ? group.StartDate : from;
        for (var i = 0; i < MaxDays && date <= group.EndDate; i++, date = date.AddDays(1))
            if (Runs(shift, date)) yield return date;
    }

    public static bool Runs(JobApplication shift, DateOnly date) =>
        ApplicationWorkSchedule.GetJobType(shift) == JobType.SpecificShift
            ? shift.JobTimeSlot?.WorkDate == date
            : shift.JobRecurringShift is { } group && date >= group.StartDate && date <= group.EndDate &&
                JourneyShiftEvaluator.ParseCommittedIsoDays(group.DaysOfWeek).Contains(JourneyShiftEvaluator.ToIsoDayOfWeek(date));

    public static ShiftOccurrence OccurrenceOn(JobApplication shift, DateOnly date) =>
        shift.JobTimeSlot is { } slot
            ? SecondShiftRules.ToOccurrence(date, slot.StartTime, slot.EndTime)
            : SecondShiftRules.ToOccurrence(date, shift.JobRecurringShift!.StartTime, shift.JobRecurringShift.EndTime);

    /// <summary>Mọi khoảng bận nằm trong khoảng giữa hai ca, gộp thành một khối.</summary>
    private static (DateTime, DateTime)? BusyBetween(
        IReadOnlyList<(DateTime Start, DateTime End)> blocks, ShiftOccurrence first, ShiftOccurrence second)
    {
        var inside = blocks.Where(block => block.Start < second.StartLocal && block.End > first.EndLocal).ToArray();
        return inside.Length == 0 ? null : (inside.Min(block => block.Start), inside.Max(block => block.End));
    }
}

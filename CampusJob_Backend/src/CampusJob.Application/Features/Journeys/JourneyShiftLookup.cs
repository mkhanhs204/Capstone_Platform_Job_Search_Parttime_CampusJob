using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Jobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Journeys;

/// <summary>Một ca (một ngày hoặc hằng tuần) của tin, ở dạng dùng chung cho các API hành trình.</summary>
internal sealed record JourneyShiftTarget(
    string ShiftRef,
    string? Name,
    TimeSpan StartTime,
    TimeSpan EndTime,
    JobApplication Target,
    Func<DateOnly, bool> RunsOn,
    IReadOnlyList<int> CommittedDays);

internal static class JourneyShiftLookup
{
    public const double SamePlaceMeters = 15;

    public static JourneyShiftTarget? Find(Job job, string shiftRef)
    {
        if (job.JobType == JobType.SpecificShift &&
            JourneyRequestRules.TryParsePrefixedId(shiftRef, "slot:") is { } slotId &&
            job.JobTimeSlots.FirstOrDefault(x => x.Id == slotId) is { } slot)
        {
            return ForSlot(job, slot);
        }

        if (job.JobType == JobType.RecurringParttime &&
            JourneyRequestRules.TryParsePrefixedId(shiftRef, "recurring:") is { } groupId &&
            job.RecurringShifts.FirstOrDefault(x => x.Id == groupId) is { } group)
        {
            var days = JourneyShiftEvaluator.ParseCommittedIsoDays(group.DaysOfWeek);
            return new JourneyShiftTarget(
                $"recurring:{group.Id}",
                string.IsNullOrWhiteSpace(group.ShiftName)
                    ? JobPostingValidationRules.GenerateDefaultShiftName(group.StartTime, group.EndTime)
                    : group.ShiftName,
                group.StartTime,
                group.EndTime,
                new JobApplication { Job = job, JobId = job.Id, JobRecurringShift = group, JobRecurringShiftId = group.Id },
                date => date >= group.StartDate && date <= group.EndDate &&
                    days.Contains(JourneyShiftEvaluator.ToIsoDayOfWeek(date)),
                days);
        }

        return null;
    }

    public static JourneyShiftTarget ForSlot(Job job, JobTimeSlot slot) => new(
        $"slot:{slot.Id}",
        JobPostingValidationRules.GenerateDefaultShiftName(slot.StartTime, slot.EndTime),
        slot.StartTime,
        slot.EndTime,
        new JobApplication { Job = job, JobId = job.Id, JobTimeSlot = slot, JobTimeSlotId = slot.Id },
        date => date == slot.WorkDate,
        []);

    public static double DistanceMeters(RoutePoint from, RoutePoint to)
    {
        const double earthRadius = 6_371_000;
        static double Radians(double degrees) => degrees * Math.PI / 180;

        var deltaLatitude = Radians(to.Latitude - from.Latitude);
        var deltaLongitude = Radians(to.Longitude - from.Longitude);
        var a = Math.Pow(Math.Sin(deltaLatitude / 2), 2)
            + Math.Cos(Radians(from.Latitude)) * Math.Cos(Radians(to.Latitude)) * Math.Pow(Math.Sin(deltaLongitude / 2), 2);
        return 2 * earthRadius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

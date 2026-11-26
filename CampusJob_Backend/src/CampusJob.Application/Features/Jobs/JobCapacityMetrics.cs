using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Jobs;

public readonly record struct JobCapacityEvaluation(
    bool HasOpenTarget,
    int OpenShiftCount,
    int OpenVacancies,
    int AvailableTargetCount,
    (DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime)? NextOccurrence);

public static class JobCapacityMetrics
{
    public static JobCapacityEvaluation Evaluate(Job job, JobSearchCriteriaDto criteria, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(job);
        criteria ??= new JobSearchCriteriaDto();

        var hasScheduleFilter = JobSearchSchedule.HasScheduleFilter(criteria);

        if (job.JobType == JobType.ProjectDeadline)
        {
            if (hasScheduleFilter)
            {
                return new JobCapacityEvaluation(false, 0, 0, 0, null);
            }

            var snapshot = BuildSnapshot(job);
            var projectTarget = new JobApplication { Job = job, JobId = job.Id };
            var remaining = RemainingWithSnapshot(projectTarget, snapshot, nowUtc);
            return remaining > 0
                ? new JobCapacityEvaluation(true, 0, remaining, remaining, null)
                : new JobCapacityEvaluation(false, 0, 0, 0, null);
        }

        if (job.JobType == JobType.SpecificShift)
        {
            if (job.JobTimeSlots is null || job.JobTimeSlots.Count == 0)
            {
                return new JobCapacityEvaluation(false, 0, 0, 0, null);
            }

            var snapshot = BuildSnapshot(job);
            var openShiftCount = 0;
            var openVacancies = 0;
            (DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime)? nextOccurrence = null;

            foreach (var slot in job.JobTimeSlots)
            {
                if (criteria.WorkDate.HasValue && slot.WorkDate != criteria.WorkDate.Value)
                    continue;
                if (!JobSearchSchedule.HoursMatch(slot.StartTime, slot.EndTime, criteria))
                    continue;

                var target = new JobApplication
                {
                    Job = job,
                    JobId = job.Id,
                    JobTimeSlot = slot,
                    JobTimeSlotId = slot.Id
                };
                var remaining = RemainingWithSnapshot(target, snapshot, nowUtc);
                if (remaining <= 0)
                    continue;

                openShiftCount++;
                openVacancies += remaining;

                var candidate = (slot.WorkDate, slot.StartTime, slot.EndTime);
                if (!nextOccurrence.HasValue || CompareOccurrence(candidate, nextOccurrence.Value) < 0)
                {
                    nextOccurrence = candidate;
                }
            }

            return openShiftCount > 0 && openVacancies > 0
                ? new JobCapacityEvaluation(true, openShiftCount, openVacancies, openShiftCount, nextOccurrence)
                : new JobCapacityEvaluation(false, 0, 0, 0, null);
        }

        if (job.JobType == JobType.RecurringParttime)
        {
            if (job.RecurringShifts is null || job.RecurringShifts.Count == 0)
            {
                return new JobCapacityEvaluation(false, 0, 0, 0, null);
            }

            var snapshot = BuildSnapshot(job);
            var openShiftCount = 0;
            var openVacancies = 0;
            (DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime)? nextOccurrence = null;

            foreach (var group in job.RecurringShifts)
            {
                if (criteria.WorkDate.HasValue && (criteria.WorkDate.Value < group.StartDate || criteria.WorkDate.Value > group.EndDate))
                    continue;
                if (!JobSearchSchedule.HoursMatch(group.StartTime, group.EndTime, criteria))
                    continue;

                var dates = VietnamTimeHelper.GetRecurringWorkDates(
                    criteria.WorkDate ?? group.StartDate,
                    criteria.WorkDate ?? group.EndDate,
                    group.DaysOfWeek);
                if (!dates.HasValue)
                    continue;

                var target = new JobApplication
                {
                    Job = job,
                    JobId = job.Id,
                    JobRecurringShift = group,
                    JobRecurringShiftId = group.Id
                };
                var remaining = RemainingWithSnapshot(target, snapshot, nowUtc);
                if (remaining <= 0)
                    continue;

                openShiftCount++;
                openVacancies += remaining;

                var candidate = (dates.Value.First, group.StartTime, group.EndTime);
                if (!nextOccurrence.HasValue || CompareOccurrence(candidate, nextOccurrence.Value) < 0)
                {
                    nextOccurrence = candidate;
                }
            }

            return openShiftCount > 0 && openVacancies > 0
                ? new JobCapacityEvaluation(true, openShiftCount, openVacancies, openShiftCount, nextOccurrence)
                : new JobCapacityEvaluation(false, 0, 0, 0, null);
        }

        return new JobCapacityEvaluation(false, 0, 0, 0, null);
    }

    private static OfferMutationSnapshot BuildSnapshot(Job job)
    {
        var jobApps = job.Applications ?? [];
        var slotApps = job.JobTimeSlots?.SelectMany(s => s.Applications ?? []) ?? [];
        var recurringApps = job.RecurringShifts?.SelectMany(s => s.Applications ?? []) ?? [];
        var rows = jobApps.Concat(slotApps).Concat(recurringApps).ToArray();
        return new OfferMutationSnapshot([], [], rows);
    }

    private static int RemainingWithSnapshot(JobApplication target, OfferMutationSnapshot snapshot, DateTime nowUtc)
    {
        if (target.Job is null || !OfferDeadlinePolicy.GetMaximumDeadlineUtc(target, nowUtc).HasValue)
            return 0;

        return Math.Max(0, snapshot.Capacity(target, nowUtc, false).Available);
    }

    private static int CompareOccurrence(
        (DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime) left,
        (DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime) right)
    {
        var dateCmp = left.WorkDate.CompareTo(right.WorkDate);
        return dateCmp != 0 ? dateCmp : left.StartTime.CompareTo(right.StartTime);
    }
}

using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;
namespace CampusJob.Application.Features.Jobs;

public static class JobAvailability
{
    public static int Remaining(JobApplication target, DateTime now)
    {
        if (target.Job is not { } job || !OfferDeadlinePolicy.GetMaximumDeadlineUtc(target, now).HasValue) return 0;
        var rows = job.Applications.Concat(job.JobTimeSlots.SelectMany(s => s.Applications))
            .Concat(job.RecurringShifts.SelectMany(s => s.Applications)).ToArray();
        return new OfferMutationSnapshot([], [], rows).Capacity(target, now, false).Available;
    }
    public static int Count(Job job, DateTime now) => job.JobType switch
    {
        JobType.SpecificShift => job.JobTimeSlots.Count(s => Remaining(new() { Job = job, JobId = job.Id, JobTimeSlot = s, JobTimeSlotId = s.Id }, now) > 0),
        JobType.RecurringParttime => job.RecurringShifts.Count(s => Remaining(new() { Job = job, JobId = job.Id, JobRecurringShift = s, JobRecurringShiftId = s.Id }, now) > 0),
        JobType.ProjectDeadline => Remaining(new() { Job = job, JobId = job.Id }, now),
        _ => 0
    };
}

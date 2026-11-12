using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
namespace CampusJob.Application.Features.Jobs;
public static class JobAvailability
{
    public static int Count(Job job, DateTime now)
    {
        var snapshot = new OfferMutationSnapshot([], [], job.Applications.Concat(job.JobTimeSlots.SelectMany(s=>s.Applications)).Concat(job.RecurringShifts.SelectMany(s=>s.Applications)).ToArray());
        bool Eligible(CampusJob.Domain.Entities.Application target) => OfferDeadlinePolicy.GetMaximumDeadlineUtc(target,now).HasValue && snapshot.Capacity(target,now,false).Available > 0;
        return job.JobType switch {
            JobType.SpecificShift => job.JobTimeSlots.Count(s=>Eligible(new() { Job=job,JobId=job.Id,JobTimeSlot=s,JobTimeSlotId=s.Id })),
            JobType.RecurringParttime => job.RecurringShifts.Count(s=>Eligible(new() { Job=job,JobId=job.Id,JobRecurringShift=s,JobRecurringShiftId=s.Id })),
            JobType.ProjectDeadline => Eligible(new() { Job=job,JobId=job.Id }) ? snapshot.Capacity(job,now,false).Available : 0,
            _=>0
        };
    }
}

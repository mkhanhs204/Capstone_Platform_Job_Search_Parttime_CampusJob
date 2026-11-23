using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers.Models;

public sealed record OfferMutationSnapshot(IReadOnlyList<JobApplication> Applications, IReadOnlyList<JobTimeSlot> Shifts,
    IReadOnlyList<JobApplication> Reservations, IReadOnlyList<JobRecurringShift>? RecurringShifts = null,
    IReadOnlyList<Job>? Jobs = null)
{
    public (int Confirmed, int Offered, int Available) Capacity(JobTimeSlot shift, DateTime now, bool validateTerms = true)
        => Count(shift.Vacancies, item => item.JobTimeSlotId == shift.Id, now, validateTerms);

    public (int Confirmed, int Offered, int Available) Capacity(JobRecurringShift shift, DateTime now, bool validateTerms = true)
        => Count(shift.Vacancies, item => item.JobRecurringShiftId == shift.Id && item.JobId == shift.JobId, now, validateTerms);

    public (int Confirmed, int Offered, int Available) Capacity(Job job, DateTime now, bool validateTerms = true)
    {
        if (job.JobType != JobType.ProjectDeadline) throw new AppException(ErrorCode.ApplicationShiftUnavailable);
        return Count(job.Vacancies, item => item.JobId == job.Id && !item.JobTimeSlotId.HasValue && !item.JobRecurringShiftId.HasValue,
            now, validateTerms);
    }

    public (int Confirmed, int Offered, int Available) Capacity(JobApplication application, DateTime now, bool validateTerms = true)
        => ApplicationWorkSchedule.GetJobType(application) switch
        {
            JobType.SpecificShift when application.JobTimeSlot is { } shift => Capacity(shift, now, validateTerms),
            JobType.RecurringParttime when application.JobRecurringShift is { } recurring => Capacity(recurring, now, validateTerms),
            JobType.ProjectDeadline when application.Job is { } job => Capacity(job, now, validateTerms),
            _ => throw new AppException(ErrorCode.ApplicationShiftUnavailable)
        };

    private (int Confirmed, int Offered, int Available) Count(int vacancies, Func<JobApplication, bool> matches,
        DateTime now, bool validateTerms)
    {
        var rows = Reservations.Concat(Applications).Where(matches)
            .GroupBy(item => item.Id).Select(group => group.Last()).ToArray();
        var confirmed = rows.Count(item => item.Status is ApplicationStatus.Confirmed or ApplicationStatus.Completed);
        var offered = 0;
        foreach (var row in rows.Where(item => item.Status == ApplicationStatus.Offered))
        {
            var window = OfferDeadlinePolicy.Evaluate(row, now);
            if (!window.HasValidOfferTerms || row.OfferedAtUtc > now)
            {
                if (validateTerms) throw new AppException(ErrorCode.OfferTermsInvalid);
                offered++; continue;
            }
            if (!window.IsExpired) offered++;
        }
        return (confirmed, offered, Math.Max(0, vacancies - confirmed - offered));
    }
}

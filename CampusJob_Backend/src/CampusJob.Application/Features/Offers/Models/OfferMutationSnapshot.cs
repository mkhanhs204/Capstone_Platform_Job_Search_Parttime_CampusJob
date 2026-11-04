using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers.Models;

public sealed record OfferMutationSnapshot(IReadOnlyList<JobApplication> Applications, IReadOnlyList<JobTimeSlot> Shifts,
    IReadOnlyList<JobApplication> Reservations)
{
    public (int Confirmed, int Offered, int Available) Capacity(JobTimeSlot shift, DateTime now, bool validateTerms = true)
    {
        var rows = Reservations.Concat(Applications).Where(item => item.JobTimeSlotId == shift.Id)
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
        return (confirmed, offered, Math.Max(0, shift.Vacancies - confirmed - offered));
    }
}

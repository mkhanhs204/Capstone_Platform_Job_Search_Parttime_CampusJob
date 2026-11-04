using CampusJob.Application.Features.Offers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class OfferImpactCalculatorTests
{
    [Fact]
    public void PreviewSeparatesAffectedAndBlockingRowsAndIgnoresOtherOwnerOrAdjacentShift()
    {
        var selected = Item(1, ApplicationStatus.Offered);
        var pending = Item(2, ApplicationStatus.Pending);
        var offered = Item(3, ApplicationStatus.Offered);
        var confirmed = Item(4, ApplicationStatus.Confirmed);
        var adjacent = Item(5, ApplicationStatus.Pending); adjacent.JobTimeSlot.StartTime = TimeSpan.FromHours(12);
        var foreign = Item(6, ApplicationStatus.Pending); foreign.JobSeekerId = "other";
        var impact = OfferImpactCalculator.Calculate(selected, [selected, adjacent, offered, foreign, pending, confirmed]);
        Assert.Equal(new long[] { 2, 3 }, impact.AffectedApplications.Select(item => item.ApplicationId));
        Assert.Equal(ApplicationStatus.Withdrawn, impact.AffectedApplications[0].ResultingStatus);
        Assert.Equal(ApplicationStatus.CancelledConflict, impact.AffectedApplications[1].ResultingStatus);
        Assert.Equal(4, Assert.Single(impact.BlockingConfirmedApplications).ApplicationId);
        Assert.Equal(ApplicationStatus.Pending, pending.Status);
        Assert.Empty(pending.DomainEvents);
    }

    [Fact]
    public void VersionIsStableAcrossOrderingButChangesWithMaterialMembershipStatusOrSchedule()
    {
        var selected = Item(1, ApplicationStatus.Offered);
        var a = Item(2, ApplicationStatus.Pending);
        var b = Item(3, ApplicationStatus.Pending);
        var first = OfferImpactCalculator.Calculate(selected, [a, b]).ImpactVersion;
        Assert.Equal(first, OfferImpactCalculator.Calculate(selected, [b, a]).ImpactVersion);
        Assert.NotEqual(first, OfferImpactCalculator.Calculate(selected, [a]).ImpactVersion);
        b.ChangeStatus(ApplicationStatus.Offered);
        Assert.NotEqual(first, OfferImpactCalculator.Calculate(selected, [a, b]).ImpactVersion);
        var changed = OfferImpactCalculator.Calculate(selected, [a, b]).ImpactVersion;
        b.JobTimeSlot.EndTime = TimeSpan.FromHours(11);
        Assert.NotEqual(changed, OfferImpactCalculator.Calculate(selected, [a, b]).ImpactVersion);
    }

    private static JobApplication Item(long id, ApplicationStatus status)
    {
        var item = new JobApplication { Id = id, JobId = id, JobTimeSlotId = id, JobSeekerId = "owner",
            Job = new Job { Title = "Job" }, JobTimeSlot = new JobTimeSlot { WorkDate = new(2026, 11, 4),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12) } };
        item.MoveToTestStatus(status);
        return item;
    }
}

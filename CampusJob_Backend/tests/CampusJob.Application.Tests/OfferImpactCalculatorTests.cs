using CampusJob.Application.Features.Offers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class OfferImpactCalculatorTests
{
    private static readonly DateTime Now = new(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void PreviewSeparatesAffectedAndBlockingRowsAndIgnoresOtherOwnerOrAdjacentShift()
    {
        var selected = Item(1, ApplicationStatus.Offered);
        var pending = Item(2, ApplicationStatus.Pending);
        var offered = Item(3, ApplicationStatus.Offered);
        var confirmed = Item(4, ApplicationStatus.Confirmed);
        var adjacent = Item(5, ApplicationStatus.Pending); adjacent.JobTimeSlot!.StartTime = TimeSpan.FromHours(12);
        var foreign = Item(6, ApplicationStatus.Pending); foreign.JobSeekerId = "other";
        var impact = OfferImpactCalculator.Calculate(selected, [selected, adjacent, offered, foreign, pending, confirmed], Now);
        Assert.Equal(new long[] { 2, 3 }, impact.AffectedApplications.Select(item => item.ApplicationId));
        Assert.Equal(ApplicationStatus.Withdrawn, impact.AffectedApplications[0].ResultingStatus);
        Assert.Equal(ApplicationStatus.CancelledConflict, impact.AffectedApplications[1].ResultingStatus);
        Assert.Equal(4, Assert.Single(impact.BlockingConfirmedApplications).ApplicationId);
        Assert.Equal(ApplicationStatus.Pending, pending.Status);
        Assert.Empty(pending.DomainEvents);
    }

    [Fact]
    public void VersionIsStableAcrossOrderingAndTimeWithoutListChange_ButChangesWithMaterialMembershipStatusOrSchedule()
    {
        var selected = Item(1, ApplicationStatus.Offered);
        var a = Item(2, ApplicationStatus.Pending);
        var b = Item(3, ApplicationStatus.Pending);
        var first = OfferImpactCalculator.Calculate(selected, [a, b], Now).ImpactVersion;
        Assert.Equal(first, OfferImpactCalculator.Calculate(selected, [b, a], Now).ImpactVersion);
        // Advancing nowUtc while membership does not change must keep impactVersion unchanged.
        Assert.Equal(first, OfferImpactCalculator.Calculate(selected, [a, b], Now.AddMinutes(5)).ImpactVersion);
        Assert.NotEqual(first, OfferImpactCalculator.Calculate(selected, [a], Now).ImpactVersion);
        b.ChangeStatus(ApplicationStatus.Offered);
        b.OfferedAtUtc = Now.AddHours(-1);
        b.OfferExpiresAtUtc = Now.AddHours(2);
        Assert.NotEqual(first, OfferImpactCalculator.Calculate(selected, [a, b], Now).ImpactVersion);
        var changed = OfferImpactCalculator.Calculate(selected, [a, b], Now).ImpactVersion;
        b.JobTimeSlot!.EndTime = TimeSpan.FromHours(11);
        Assert.NotEqual(changed, OfferImpactCalculator.Calculate(selected, [a, b], Now).ImpactVersion);
    }

    [Fact]
    public void OfferedOverlap_IsIncludedBeforeExpiry_AndExcludedAtExactOrPastExpiry()
    {
        var selected = Item(1, ApplicationStatus.Offered);
        var active = Item(2, ApplicationStatus.Offered, expiresOffsetHours: 1);
        var beforeExpiry = OfferImpactCalculator.Calculate(selected, [active], Now);
        var affected = Assert.Single(beforeExpiry.AffectedApplications);
        Assert.Equal(2, affected.ApplicationId);
        Assert.Equal(ApplicationStatus.CancelledConflict, affected.ResultingStatus);

        // Time advances to 1 tick before expiry -> still affected and same impactVersion.
        var justBefore = OfferImpactCalculator.Calculate(selected, [active], Now.AddHours(1).AddTicks(-1));
        Assert.Single(justBefore.AffectedApplications);
        Assert.Equal(beforeExpiry.ImpactVersion, justBefore.ImpactVersion);

        // Exact expiry boundary -> excluded from impact and impactVersion changes.
        var atExpiry = OfferImpactCalculator.Calculate(selected, [active], Now.AddHours(1));
        Assert.Empty(atExpiry.AffectedApplications);
        Assert.NotEqual(beforeExpiry.ImpactVersion, atExpiry.ImpactVersion);

        // Past expiry -> excluded and B remains OFFERED with no events.
        var pastExpiry = OfferImpactCalculator.Calculate(selected, [active], Now.AddHours(2));
        Assert.Empty(pastExpiry.AffectedApplications);
        Assert.Equal(ApplicationStatus.Offered, active.Status);
        Assert.Empty(active.DomainEvents);
    }

    [Theory]
    [InlineData("missing-offered")]
    [InlineData("missing-expires")]
    [InlineData("expired-before-offered")]
    [InlineData("exceeds-twelve-hours")]
    [InlineData("future-offered")]
    public void OfferedOverlap_WithMissingOrInvalidTerms_IsExcludedWithoutThrowing(string fault)
    {
        var selected = Item(1, ApplicationStatus.Offered);
        var malformed = Item(2, ApplicationStatus.Offered);
        switch (fault)
        {
            case "missing-offered": malformed.OfferedAtUtc = null; break;
            case "missing-expires": malformed.OfferExpiresAtUtc = null; break;
            case "expired-before-offered": malformed.OfferExpiresAtUtc = malformed.OfferedAtUtc; break;
            case "exceeds-twelve-hours": malformed.OfferExpiresAtUtc = malformed.OfferedAtUtc!.Value.AddHours(13); break;
            case "future-offered": malformed.OfferedAtUtc = Now.AddMinutes(10); malformed.OfferExpiresAtUtc = Now.AddHours(2); break;
        }

        var impact = OfferImpactCalculator.Calculate(selected, [malformed], Now);
        Assert.Empty(impact.AffectedApplications);
        Assert.Empty(impact.BlockingConfirmedApplications);
        Assert.Equal(ApplicationStatus.Offered, malformed.Status);
    }

    [Fact]
    public void OvernightAndRecurringOverlaps_RespectExpiryFilterWhileKeepingPendingAndConfirmedRules()
    {
        // Overnight specific shifts: 22:00 - 02:00 overlaps next-day 01:00 - 03:00.
        var overnightSelected = Item(1, ApplicationStatus.Offered);
        overnightSelected.JobTimeSlot!.WorkDate = new(2026, 11, 4);
        overnightSelected.JobTimeSlot.StartTime = TimeSpan.FromHours(22);
        overnightSelected.JobTimeSlot.EndTime = TimeSpan.FromHours(2);
        overnightSelected.OfferExpiresAtUtc = Now.AddHours(11);

        var overnightOfferedExpired = Item(2, ApplicationStatus.Offered);
        overnightOfferedExpired.JobTimeSlot!.WorkDate = new(2026, 11, 5);
        overnightOfferedExpired.JobTimeSlot.StartTime = TimeSpan.FromHours(1);
        overnightOfferedExpired.JobTimeSlot.EndTime = TimeSpan.FromHours(3);
        overnightOfferedExpired.OfferExpiresAtUtc = Now; // Exact expiry.

        var overnightPending = Item(3, ApplicationStatus.Pending);
        overnightPending.JobTimeSlot!.WorkDate = new(2026, 11, 5);
        overnightPending.JobTimeSlot.StartTime = TimeSpan.FromHours(1);
        overnightPending.JobTimeSlot.EndTime = TimeSpan.FromHours(3);

        var overnightConfirmed = Item(4, ApplicationStatus.Confirmed);
        overnightConfirmed.JobTimeSlot!.WorkDate = new(2026, 11, 5);
        overnightConfirmed.JobTimeSlot.StartTime = TimeSpan.FromHours(1);
        overnightConfirmed.JobTimeSlot.EndTime = TimeSpan.FromHours(3);

        var overnightImpact = OfferImpactCalculator.Calculate(
            overnightSelected,
            [overnightOfferedExpired, overnightPending, overnightConfirmed],
            Now);
        var overnightAffected = Assert.Single(overnightImpact.AffectedApplications);
        Assert.Equal(3, overnightAffected.ApplicationId);
        Assert.Equal(ApplicationStatus.Withdrawn, overnightAffected.ResultingStatus);
        Assert.Equal(4, Assert.Single(overnightImpact.BlockingConfirmedApplications).ApplicationId);

        // Recurring part-time shifts: [1,3] 22:00 - 02:00 overlaps [1] 21:00 - 23:00.
        var recurringSelected = Recurring(10, "[1,3]", 22, 2);
        var recurringActiveOffer = Recurring(11, "[1]", 21, 23, ApplicationStatus.Offered, expiresOffsetHours: 2);
        var recurringExpiredOffer = Recurring(12, "[1]", 21, 23, ApplicationStatus.Offered, expiresOffsetHours: 0);
        var recurringPending = Recurring(13, "[3]", 22, 23, ApplicationStatus.Pending);
        var recurringConfirmed = Recurring(14, "[1]", 23, 1, ApplicationStatus.Confirmed);

        var recurringImpact = OfferImpactCalculator.Calculate(
            recurringSelected,
            [recurringActiveOffer, recurringExpiredOffer, recurringPending, recurringConfirmed],
            Now);
        Assert.Equal(new long[] { 11, 13 }, recurringImpact.AffectedApplications.Select(a => a.ApplicationId));
        Assert.Equal(ApplicationStatus.CancelledConflict, recurringImpact.AffectedApplications[0].ResultingStatus);
        Assert.Equal(ApplicationStatus.Withdrawn, recurringImpact.AffectedApplications[1].ResultingStatus);
        Assert.Equal(14, Assert.Single(recurringImpact.BlockingConfirmedApplications).ApplicationId);
    }

    private static JobApplication Item(long id, ApplicationStatus status, double expiresOffsetHours = 6)
    {
        var item = new JobApplication
        {
            Id = id,
            JobId = id,
            JobTimeSlotId = id,
            JobSeekerId = "owner",
            Job = new Job { Title = "Job", JobType = JobType.SpecificShift },
            JobTimeSlot = new JobTimeSlot
            {
                WorkDate = new(2026, 11, 4),
                StartTime = TimeSpan.FromHours(8),
                EndTime = TimeSpan.FromHours(12)
            }
        };
        if (status == ApplicationStatus.Offered)
        {
            item.OfferedAtUtc = Now.AddHours(-1);
            item.OfferExpiresAtUtc = Now.AddHours(expiresOffsetHours);
        }
        item.MoveToTestStatus(status);
        return item;
    }

    private static JobApplication Recurring(long id, string daysOfWeek, int startHour, int endHour,
        ApplicationStatus status = ApplicationStatus.Offered, double expiresOffsetHours = 6)
    {
        var item = new JobApplication
        {
            Id = id,
            JobId = id,
            JobRecurringShiftId = id,
            JobSeekerId = "owner",
            Job = new Job { Id = id, Title = "Recurring", JobType = JobType.RecurringParttime },
            JobRecurringShift = new JobRecurringShift
            {
                Id = id,
                JobId = id,
                ShiftName = "Shift",
                DaysOfWeek = daysOfWeek,
                StartDate = new(2026, 11, 9),
                EndDate = new(2026, 12, 1),
                StartTime = TimeSpan.FromHours(startHour),
                EndTime = TimeSpan.FromHours(endHour),
                Vacancies = 3
            }
        };
        if (status == ApplicationStatus.Offered)
        {
            item.OfferedAtUtc = Now.AddHours(-1);
            item.OfferExpiresAtUtc = Now.AddHours(expiresOffsetHours);
        }
        item.MoveToTestStatus(status);
        return item;
    }
}

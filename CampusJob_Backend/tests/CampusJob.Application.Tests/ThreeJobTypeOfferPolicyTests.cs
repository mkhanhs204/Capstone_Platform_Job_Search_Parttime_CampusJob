using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class ThreeJobTypeOfferPolicyTests
{
    private static readonly DateTime Now = new(2026, 11, 8, 19, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void RecruiterAndSeekerOverlapEntryPointsAgree()
    {
        var selected = Recurring(1);
        var other = Recurring(2);
        Assert.Equal(OfferImpactCalculator.SeekerOverlaps(selected, other), OfferImpactCalculator.Overlaps(selected, other));
    }

    [Fact]
    public void RecurringOfferUsesFirstActualWeekdayAndStrictDeadline()
    {
        var item = Recurring(1);
        item.JobRecurringShift!.StartDate = new(2026, 11, 8); // Sunday, not a work day.
        item.JobRecurringShift.DaysOfWeek = "[1,3]";
        var expected = new DateTime(2026, 11, 9, 1, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, Now));
        item.OfferedAtUtc = Now;
        item.OfferExpiresAtUtc = expected;
        item.MoveToTestStatus(ApplicationStatus.Offered);
        Assert.True(OfferDeadlinePolicy.Evaluate(item, expected.AddTicks(-1)).CanRespond);
        Assert.True(OfferDeadlinePolicy.Evaluate(item, expected).IsExpired);
        Assert.False(OfferDeadlinePolicy.Evaluate(item, expected).CanRespond);
        Assert.Null(OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, expected));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[0]")]
    [InlineData("[8]")]
    [InlineData("[1.5]")]
    [InlineData("broken")]
    public void InvalidRecurringWeekdaysNeverGrantAnOfferWindow(string days)
    {
        var item = Recurring(1);
        item.JobRecurringShift!.DaysOfWeek = days;
        Assert.Null(OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, Now));
        Assert.Null(ApplicationWorkSchedule.GetWindowUtc(item));
    }

    [Fact]
    public void RecurringGroupWithoutAnActualWorkDayIsInvalid()
    {
        var item = Recurring(1);
        item.JobRecurringShift!.StartDate = item.JobRecurringShift.EndDate = new(2026, 11, 8);
        Assert.Null(OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, Now));
    }

    [Theory]
    [InlineData(20, 30, 12)]
    [InlineData(5, 30, 5)]
    [InlineData(20, 3, 3)]
    public void ProjectDeadlineCapsTwelveHoursRecruitmentAndDelivery(int recruitmentHours, int deliveryHours, int expectedHours)
    {
        var item = Project(1);
        item.Job.ExpiredAtUtc = Now.AddHours(recruitmentHours);
        item.Job.Deadline = Now.AddHours(deliveryHours);
        Assert.Equal(Now.AddHours(expectedHours), OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, Now));
        item.OfferedAtUtc = Now;
        item.OfferExpiresAtUtc = Now.AddHours(expectedHours);
        item.MoveToTestStatus(ApplicationStatus.Offered);
        Assert.True(OfferDeadlinePolicy.Evaluate(item, Now).HasValidOfferTerms);
        Assert.True(OfferDeadlinePolicy.Evaluate(item, Now).CanRespond);
        Assert.True(OfferDeadlinePolicy.Evaluate(item, item.OfferExpiresAtUtc.Value).IsExpired);
    }

    [Fact]
    public void ProjectRequiresDeadlineAndNoShiftIdentifiersAndDoesNotExtendStoredTerms()
    {
        var item = Project(1);
        item.OfferedAtUtc = Now;
        item.OfferExpiresAtUtc = Now.AddHours(1);
        item.MoveToTestStatus(ApplicationStatus.Offered);
        Assert.Equal(Now.AddHours(1), OfferDeadlinePolicy.Evaluate(item, Now).EffectiveDeadlineUtc);
        item.JobTimeSlotId = 2;
        Assert.False(OfferDeadlinePolicy.Evaluate(item, Now).HasValidOfferTerms);
        item.JobTimeSlotId = null;
        item.Job.Deadline = null;
        Assert.Null(OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, Now));
        item.Job.Deadline = Now;
        Assert.Null(OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, Now));
    }

    [Fact]
    public void OvernightRecurringShiftOverlapsNextDaySpecificAndRecurringButNotAdjacent()
    {
        var mondayNight = Recurring(1);
        mondayNight.JobRecurringShift!.StartTime = TimeSpan.FromHours(22);
        mondayNight.JobRecurringShift.EndTime = TimeSpan.FromHours(2);
        var tuesday = Specific(2, new(2026, 11, 10), 1, 3);
        Assert.True(OfferImpactCalculator.SeekerOverlaps(mondayNight, tuesday));
        Assert.True(OfferImpactCalculator.SeekerOverlaps(tuesday, mondayNight));
        tuesday.JobTimeSlot!.StartTime = TimeSpan.FromHours(2);
        Assert.False(OfferImpactCalculator.SeekerOverlaps(mondayNight, tuesday));
        var tuesdayRecurring = Recurring(3);
        tuesdayRecurring.JobRecurringShift!.DaysOfWeek = "[2]";
        tuesdayRecurring.JobRecurringShift.StartTime = TimeSpan.FromHours(1);
        tuesdayRecurring.JobRecurringShift.EndTime = TimeSpan.FromHours(3);
        Assert.True(OfferImpactCalculator.SeekerOverlaps(mondayNight, tuesdayRecurring));
    }

    [Fact]
    public void RecurringScheduleDoesNotOccupyGapsAndRespectsDateRangeEdges()
    {
        var monday = Recurring(1);
        Assert.False(OfferImpactCalculator.SeekerOverlaps(monday, Specific(2, new(2026, 11, 10), 9, 10)));
        Assert.True(OfferImpactCalculator.SeekerOverlaps(monday, Specific(3, new(2026, 11, 9), 9, 10)));
        monday.JobRecurringShift!.EndDate = new(2026, 11, 9);
        Assert.False(OfferImpactCalculator.SeekerOverlaps(monday, Specific(4, new(2026, 11, 16), 9, 10)));
        Assert.False(OfferImpactCalculator.SeekerOverlaps(monday, Specific(5, new(2026, 11, 2), 9, 10)));
    }

    [Fact]
    public void LongRecurringRangesAreComparedAsWeekdayPatterns()
    {
        var monday = Recurring(1);
        monday.JobRecurringShift!.StartDate = new(100, 1, 1);
        monday.JobRecurringShift.EndDate = new(9900, 1, 1);
        var tuesday = Recurring(2);
        tuesday.JobRecurringShift!.StartDate = monday.JobRecurringShift.StartDate;
        tuesday.JobRecurringShift.EndDate = monday.JobRecurringShift.EndDate;
        tuesday.JobRecurringShift.DaysOfWeek = "[2]";
        Assert.False(OfferImpactCalculator.SeekerOverlaps(monday, tuesday));
        tuesday.JobRecurringShift.DaysOfWeek = "[1]";
        Assert.True(OfferImpactCalculator.SeekerOverlaps(monday, tuesday));
    }

    [Fact]
    public void ProjectImpactIsEmptyAndStableButTracksDeadlineChanges()
    {
        var project = Project(1);
        var other = Recurring(2);
        var impact = OfferImpactCalculator.Calculate(project, [other], Now);
        Assert.Empty(impact.AffectedApplications);
        Assert.Empty(impact.BlockingConfirmedApplications);
        Assert.Equal(impact.ImpactVersion, OfferImpactCalculator.Calculate(project, [], Now).ImpactVersion);
        project.Job.Deadline = project.Job.Deadline!.Value.AddHours(1);
        Assert.NotEqual(impact.ImpactVersion, OfferImpactCalculator.Calculate(project, [], Now).ImpactVersion);
        Assert.False(OfferImpactCalculator.SeekerOverlaps(other, project));
    }

    [Fact]
    public void MixedImpactPreservesSeparationAndVersionsRecurringSchedule()
    {
        var recurring = Recurring(1);
        var pending = Specific(2, new(2026, 11, 9), 9, 10);
        var confirmed = Specific(3, new(2026, 11, 9), 9, 10);
        confirmed.MoveToTestStatus(ApplicationStatus.Confirmed);
        var project = Project(4);
        var impact = OfferImpactCalculator.Calculate(recurring, [pending, confirmed, project], Now);
        Assert.Equal(2, Assert.Single(impact.AffectedApplications).ApplicationId);
        Assert.Equal(3, Assert.Single(impact.BlockingConfirmedApplications).ApplicationId);
        Assert.Equal(JobType.SpecificShift, impact.AffectedApplications[0].JobType);
        var version = impact.ImpactVersion;
        recurring.JobRecurringShift!.DaysOfWeek = "[1,3]";
        Assert.NotEqual(version, OfferImpactCalculator.Calculate(recurring, [pending, confirmed, project], Now).ImpactVersion);
        var canonical = OfferImpactCalculator.Calculate(recurring, [pending, confirmed], Now).ImpactVersion;
        recurring.JobRecurringShift.DaysOfWeek = "[3,1,1]";
        Assert.Equal(canonical, OfferImpactCalculator.Calculate(recurring, [confirmed, pending], Now).ImpactVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CapacityCountsReservationsOnceAndKeepsCompletedSeats(bool project)
    {
        var target = project ? Project(1) : Recurring(1);
        var confirmed = project ? Project(2) : Recurring(2);
        var completed = project ? Project(3) : Recurring(3);
        var expired = project ? Project(4) : Recurring(4);
        foreach (var item in new[] { confirmed, completed, expired })
        {
            item.JobId = target.JobId;
            item.Job = target.Job;
            item.JobRecurringShiftId = target.JobRecurringShiftId;
            item.JobRecurringShift = target.JobRecurringShift;
        }
        target.OfferedAtUtc = Now;
        target.OfferExpiresAtUtc = Now.AddHours(1);
        target.MoveToTestStatus(ApplicationStatus.Offered);
        confirmed.MoveToTestStatus(ApplicationStatus.Confirmed);
        completed.MoveToTestStatus(ApplicationStatus.Completed);
        expired.OfferedAtUtc = Now.AddHours(-2);
        expired.OfferExpiresAtUtc = Now;
        expired.MoveToTestStatus(ApplicationStatus.Offered);
        var unrelated = project ? Project(5) : Recurring(5);
        unrelated.MoveToTestStatus(ApplicationStatus.Confirmed);
        var snapshot = new OfferMutationSnapshot([target, confirmed, completed], [], [target, expired, unrelated]);
        Assert.Equal((2, 1, 0), snapshot.Capacity(target, Now));
        Assert.Equal(ApplicationStatus.Offered, target.Status);
        target.OfferExpiresAtUtc = null;
        Assert.Throws<AppException>(() => snapshot.Capacity(target, Now));
        Assert.Equal((2, 1, 0), snapshot.Capacity(target, Now, false));
    }

    private static JobApplication Project(long id) => new()
    {
        Id = id, JobId = id, JobSeekerId = "owner", Job = new Job
        { Id = id, JobType = JobType.ProjectDeadline, Deadline = Now.AddDays(5), Vacancies = 3 }
    };

    private static JobApplication Recurring(long id) => new()
    {
        Id = id, JobId = id, JobRecurringShiftId = id, JobSeekerId = "owner",
        Job = new Job { Id = id, JobType = JobType.RecurringParttime },
        JobRecurringShift = new JobRecurringShift
        {
            Id = id, JobId = id, DaysOfWeek = "[1]", StartDate = new(2026, 11, 9), EndDate = new(2026, 12, 1),
            StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 3
        }
    };

    private static JobApplication Specific(long id, DateOnly date, int start, int end) => new()
    {
        Id = id, JobId = id, JobTimeSlotId = id, JobSeekerId = "owner",
        Job = new Job { Id = id, JobType = JobType.SpecificShift },
        JobTimeSlot = new JobTimeSlot
        { Id = id, JobId = id, WorkDate = date, StartTime = TimeSpan.FromHours(start), EndTime = TimeSpan.FromHours(end) }
    };
}

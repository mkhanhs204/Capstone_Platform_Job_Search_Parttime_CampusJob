using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;
using CampusJob.Domain.Exceptions;
using CampusJob.Domain.Rules;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Domain.Tests;

public class ApplicationTransitionTests
{
    private static readonly DateTime Before = new(2026, 11, 3, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime After = Before.AddMinutes(1);
    private static readonly Dictionary<ApplicationTransitionFlow, HashSet<(ApplicationStatus, ApplicationStatus)>> Approved = new()
    {
        [ApplicationTransitionFlow.Recruitment] = [
            (ApplicationStatus.Pending, ApplicationStatus.Offered), (ApplicationStatus.Pending, ApplicationStatus.Rejected),
            (ApplicationStatus.Pending, ApplicationStatus.Withdrawn), (ApplicationStatus.Offered, ApplicationStatus.Confirmed),
            (ApplicationStatus.Offered, ApplicationStatus.Declined), (ApplicationStatus.Offered, ApplicationStatus.OfferExpired),
            (ApplicationStatus.Offered, ApplicationStatus.CancelledConflict), (ApplicationStatus.Confirmed, ApplicationStatus.Completed),
            (ApplicationStatus.Confirmed, ApplicationStatus.NoShow)],
        [ApplicationTransitionFlow.DirectAssignment] = [(ApplicationStatus.Pending, ApplicationStatus.Confirmed)],
        [ApplicationTransitionFlow.Attendance] = [(ApplicationStatus.Confirmed, ApplicationStatus.Completed),
            (ApplicationStatus.Confirmed, ApplicationStatus.NoShow), (ApplicationStatus.Confirmed, ApplicationStatus.Withdrawn)],
        [ApplicationTransitionFlow.AutomaticCompletion] = [(ApplicationStatus.Confirmed, ApplicationStatus.Completed)]
    };

    public static IEnumerable<object[]> FlowCases()
    {
        foreach (var flow in Enum.GetValues<ApplicationTransitionFlow>())
        foreach (var current in Enum.GetValues<ApplicationStatus>())
        foreach (var next in Enum.GetValues<ApplicationStatus>())
            yield return [current, next, flow];
    }

    public static IEnumerable<object[]> StatePairs()
    {
        foreach (var current in Enum.GetValues<ApplicationStatus>())
        foreach (var next in Enum.GetValues<ApplicationStatus>())
            yield return [current, next];
    }

    [Theory]
    [MemberData(nameof(FlowCases))]
    public void ExplicitFlow_EnforcesBusinessMatrixWithoutPartialMutation(ApplicationStatus current, ApplicationStatus next, ApplicationTransitionFlow flow)
    {
        var expected = current == next || Approved[flow].Contains((current, next));
        Assert.Equal(expected, ApplicationTransitionRules.CanTransition(current, next, flow));
        AssertEntityTransition(current, next, flow, expected);
    }

    [Theory]
    [MemberData(nameof(StatePairs))]
    public void ExistingCallers_KeepSupportedRecruitmentAndStaffPathsButRejectOtherJumps(ApplicationStatus current, ApplicationStatus next)
    {
        var expected = current == next || Approved.Values.Any(pairs => pairs.Contains((current, next)));
        Assert.Equal(expected, ApplicationTransitionRules.CanTransition(current, next));
        AssertEntityTransition(current, next, null, expected);
    }

    [Fact]
    public void Recruitment_CannotUseDirectAssignmentOrExcusedAbsenceShortcuts()
    {
        var application = new ApplicationEntity();
        Assert.Throws<InvalidApplicationTransitionException>(() => application.ChangeStatus(ApplicationStatus.Confirmed, After, ApplicationTransitionFlow.Recruitment));
        application.ChangeStatus(ApplicationStatus.Confirmed, After, ApplicationTransitionFlow.DirectAssignment);
        Assert.Throws<InvalidApplicationTransitionException>(() => application.ChangeStatus(ApplicationStatus.Withdrawn, After, ApplicationTransitionFlow.Recruitment));
        application.ChangeStatus(ApplicationStatus.Withdrawn, After, ApplicationTransitionFlow.Attendance);
        Assert.Equal(ApplicationStatus.Withdrawn, application.Status);
    }

    [Fact]
    public void ExistingCuongAssignmentAndExcusedAttendanceCallsRemainCompatible()
    {
        var application = new ApplicationEntity { ConfirmedAtUtc = Before };
        application.ChangeStatus(ApplicationStatus.Confirmed);
        application.ChangeStatus(ApplicationStatus.Withdrawn);
        Assert.Equal(ApplicationStatus.Withdrawn, application.Status);
        Assert.Equal(2, application.DomainEvents.Count);
        Assert.Throws<InvalidApplicationTransitionException>(() => application.ChangeStatus(ApplicationStatus.Confirmed));
    }

    [Fact]
    public void ExistingHoangCompletionCallRemainsCompatibleAndRequiresConfirmed()
    {
        var application = new ApplicationEntity();
        Assert.Throws<InvalidApplicationTransitionException>(() => application.ChangeStatus(ApplicationStatus.Completed));
        application.MoveToTestStatus(ApplicationStatus.Confirmed);
        application.ChangeStatus(ApplicationStatus.Completed);
        Assert.Equal(ApplicationStatus.Completed, application.Status);
        Assert.Throws<InvalidApplicationTransitionException>(() => application.ChangeStatus(ApplicationStatus.NoShow));
    }

    [Fact]
    public void UnknownStatesAndFlowAreRejectedEvenForSameValue()
    {
        foreach (var invalid in new[] { (ApplicationStatus)(-1), (ApplicationStatus)999 })
        {
            Assert.False(ApplicationTransitionRules.CanTransition(invalid, invalid));
            Assert.False(ApplicationTransitionRules.CanTransition(ApplicationStatus.Pending, invalid));
            Assert.Throws<InvalidApplicationTransitionException>(() => new ApplicationEntity().ChangeStatus(invalid));
        }
        Assert.False(ApplicationTransitionRules.CanTransition(ApplicationStatus.Pending, ApplicationStatus.Pending, (ApplicationTransitionFlow)999));
        Assert.Throws<InvalidApplicationTransitionException>(() => new ApplicationEntity().ChangeStatus(ApplicationStatus.Pending, After, (ApplicationTransitionFlow)999));
    }

    [Fact]
    public void TerminalStatesCannotBeReopenedByAnyWorkflow()
    {
        foreach (var terminal in new[] { ApplicationStatus.Declined, ApplicationStatus.OfferExpired, ApplicationStatus.CancelledConflict,
                     ApplicationStatus.Rejected, ApplicationStatus.Withdrawn, ApplicationStatus.Completed, ApplicationStatus.NoShow })
        {
            Assert.True(ApplicationTransitionRules.IsTerminal(terminal));
            foreach (var next in Enum.GetValues<ApplicationStatus>().Where(status => status != terminal))
                Assert.False(ApplicationTransitionRules.CanTransition(terminal, next));
        }
        Assert.False(ApplicationTransitionRules.IsTerminal(ApplicationStatus.Pending));
        Assert.False(ApplicationTransitionRules.IsTerminal(ApplicationStatus.Offered));
        Assert.False(ApplicationTransitionRules.IsTerminal(ApplicationStatus.Confirmed));
    }

    private static void AssertEntityTransition(ApplicationStatus current, ApplicationStatus next, ApplicationTransitionFlow? flow, bool expected)
    {
        var application = new ApplicationEntity { Id = 42, JobSeekerId = "owner", CvSnapshotUrl = "snapshot", StatusReason = "previous-reason" };
        application.MoveToTestStatus(current);
        application.UpdatedAtUtc = Before;
        void Transition()
        {
            if (flow.HasValue) application.ChangeStatus(next, After, flow.Value);
            else application.ChangeStatus(next, After);
        }
        if (expected) Transition();
        else
        {
            var error = Assert.Throws<InvalidApplicationTransitionException>(Transition);
            Assert.Equal(current, error.PreviousStatus);
            Assert.Equal(next, error.RequestedStatus);
            Assert.Equal(flow, error.Flow);
        }
        var changed = expected && current != next;
        Assert.Equal(changed ? next : current, application.Status);
        Assert.Equal(changed ? After : Before, application.UpdatedAtUtc);
        Assert.Equal("snapshot", application.CvSnapshotUrl);
        Assert.Equal("previous-reason", application.StatusReason);
        if (changed)
        {
            var domainEvent = Assert.IsType<ApplicationStatusChangedEvent>(Assert.Single(application.DomainEvents));
            Assert.Equal(current, domainEvent.PreviousStatus);
            Assert.Equal(next, domainEvent.NewStatus);
            Assert.Equal(After, domainEvent.OccurredOnUtc);
        }
        else Assert.Empty(application.DomainEvents);
    }
}

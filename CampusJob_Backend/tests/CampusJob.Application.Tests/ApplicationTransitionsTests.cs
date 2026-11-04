using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Enums;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class ApplicationTransitionsTests
{
    [Fact]
    public void RecruitmentAdapter_RejectsStaffShortcutWithStandardConflict()
    {
        var application = new ApplicationEntity();
        var error = Assert.Throws<AppException>(() => ApplicationTransitions.Apply(application, ApplicationStatus.Confirmed, DateTime.UtcNow));
        Assert.Same(ErrorCode.ApplicationInvalidStateTransition, error.ErrorCode);
        Assert.Equal(ApplicationStatus.Pending, application.Status);
        Assert.Empty(application.DomainEvents);
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Confirmed, ApplicationStatus.Completed)]
    [InlineData(ApplicationStatus.Confirmed, ApplicationStatus.NoShow)]
    public void ExistingHandlers_UseRecruitmentTransitionsAndTheirOwnClock(ApplicationStatus current, ApplicationStatus target)
    {
        var application = new ApplicationEntity();
        application.MoveToTestStatus(current);
        var now = new DateTime(2026, 11, 3, 10, 0, 0, DateTimeKind.Utc);
        ApplicationTransitions.Apply(application, target, now);
        Assert.Equal(target, application.Status);
        Assert.Equal(now, application.UpdatedAtUtc);
        Assert.Single(application.DomainEvents);
    }

    [Fact]
    public void StaffAndAutomaticCompletion_RequireExplicitServerFlowInAdapter()
    {
        var application = new ApplicationEntity();
        var now = DateTime.UtcNow;
        ApplicationTransitions.Apply(application, ApplicationStatus.Confirmed, now, ApplicationTransitionFlow.DirectAssignment);
        Assert.Throws<AppException>(() => ApplicationTransitions.Apply(application, ApplicationStatus.Withdrawn, now));
        ApplicationTransitions.Apply(application, ApplicationStatus.Completed, now, ApplicationTransitionFlow.AutomaticCompletion);
        Assert.Equal(ApplicationStatus.Completed, application.Status);
    }
}

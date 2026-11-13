using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
namespace CampusJob.Application.Tests;

public class ThreeTypeDiscoveryContractTests
{
    [Fact]
    public void RecurringSearchRequiresActualWeekdayAndSupportsOvernightBounds()
    {
        var job = new Job { JobType = JobType.RecurringParttime };
        job.RecurringShifts.Add(new() { StartDate = new(2026,11,16), EndDate = new(2026,11,30), Vacancies = 1, DaysOfWeek = "[1,3,5]", StartTime = TimeSpan.FromHours(22), EndTime = TimeSpan.FromHours(2) });
        Assert.True(JobSearchSchedule.Matches(job, new(WorkDate: new(2026,11,16), StartTime: TimeSpan.FromHours(21), EndTime: TimeSpan.FromHours(3)), new DateTime(2026,11,13,0,0,0,DateTimeKind.Utc)));
        Assert.False(JobSearchSchedule.Matches(job, new(WorkDate: new(2026,11,17))));
        Assert.False(JobSearchSchedule.Matches(job, new(WorkDate: new(2026,12,7))));
        Assert.False(JobSearchSchedule.Matches(new Job { JobType = JobType.ProjectDeadline }, new(WorkDate: new(2026,11,16))));
    }

    [Theory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public void CompletedReservationsOccupyEveryTargetType(JobType type)
    {
        var now = DateTime.UtcNow;
        var job = new Job { Id = 10, JobType = type, Vacancies = 1, Deadline = now.AddDays(10) };
        var date = DateOnly.FromDateTime(now.AddDays(2));
        var slot = new JobTimeSlot { Id=11, JobId=10, WorkDate=date, StartTime=TimeSpan.FromHours(8), EndTime=TimeSpan.FromHours(12), Vacancies=1 };
        var group = new JobRecurringShift { Id=12, JobId=10, StartDate=date, EndDate=date.AddDays(10), DaysOfWeek="[1,2,3,4,5,6,7]", StartTime=slot.StartTime, EndTime=slot.EndTime, Vacancies=1 };
        if(type==JobType.SpecificShift)job.JobTimeSlots.Add(slot);
        if(type==JobType.RecurringParttime)job.RecurringShifts.Add(group);
        var item = new CampusJob.Domain.Entities.Application { Id=1, JobId=10, Job=job,
            JobTimeSlotId=type==JobType.SpecificShift?11:null, JobRecurringShiftId=type==JobType.RecurringParttime?12:null };
        item.MoveToTestStatus(ApplicationStatus.Completed); job.Applications.Add(item);
        Assert.Equal(0,JobAvailability.Count(job,now));
    }
}

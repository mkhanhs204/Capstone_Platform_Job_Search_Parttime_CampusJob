using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using App = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class AvailableScheduleSearchTests
{
    private static readonly DateTime Now = new(2026,11,13,0,0,0,DateTimeKind.Utc);
    private static readonly DateOnly Monday = new(2026,11,16);

    [Theory]
    [InlineData(JobType.SpecificShift,ApplicationStatus.Confirmed,false)]
    [InlineData(JobType.SpecificShift,ApplicationStatus.Completed,false)]
    [InlineData(JobType.SpecificShift,ApplicationStatus.Offered,false)]
    [InlineData(JobType.SpecificShift,ApplicationStatus.Offered,true)]
    [InlineData(JobType.RecurringParttime,ApplicationStatus.Confirmed,false)]
    [InlineData(JobType.RecurringParttime,ApplicationStatus.Completed,false)]
    [InlineData(JobType.RecurringParttime,ApplicationStatus.Offered,false)]
    [InlineData(JobType.RecurringParttime,ApplicationStatus.Offered,true)]
    public void TheMatchingTargetMustHaveSeatsAndExpiredOffersReleaseThem(JobType type,ApplicationStatus status,bool expired)
    {
        var job = new Job {Id=1,JobType=type};
        var slot = new JobTimeSlot {Id=11,JobId=1,WorkDate=Monday,StartTime=TimeSpan.FromHours(22),EndTime=TimeSpan.FromHours(2),Vacancies=1};
        var group = new JobRecurringShift {Id=11,JobId=1,StartDate=Monday,EndDate=Monday.AddDays(14),DaysOfWeek="[1]",StartTime=slot.StartTime,EndTime=slot.EndTime,Vacancies=1};
        if(type==JobType.SpecificShift) job.JobTimeSlots = [slot,new(){Id=12,JobId=1,WorkDate=Monday.AddDays(1),StartTime=slot.StartTime,EndTime=slot.EndTime,Vacancies=1}];
        else job.RecurringShifts = [group,new(){Id=12,JobId=1,StartDate=Monday,EndDate=Monday.AddDays(14),DaysOfWeek="[2]",StartTime=slot.StartTime,EndTime=slot.EndTime,Vacancies=1}];
        var reservation = new App {Id=31,JobId=1,Job=job,JobTimeSlotId=type==JobType.SpecificShift?11:null,JobTimeSlot=type==JobType.SpecificShift?slot:null,
            JobRecurringShiftId=type==JobType.RecurringParttime?11:null,JobRecurringShift=type==JobType.RecurringParttime?group:null,
            OfferedAtUtc=Now.AddHours(-2),OfferExpiresAtUtc=expired?Now.AddHours(-1):Now.AddHours(1)};
        reservation.MoveToTestStatus(status);job.Applications.Add(reservation);
        var monday = new JobSearchCriteriaDto(WorkDate:Monday,StartTime:TimeSpan.FromHours(21),EndTime:TimeSpan.FromHours(3));
        Assert.Equal(expired,JobSearchSchedule.Matches(job,monday,Now));
        Assert.True(JobSearchSchedule.Matches(job,monday with {WorkDate=Monday.AddDays(1)},Now));
        Assert.Equal(expired?Monday:Monday.AddDays(1),JobSearchSchedule.NextAvailableOccurrence(job,new(),Now)!.Value.WorkDate);
        Assert.False(JobSearchSchedule.Matches(job,monday with {WorkDate=Monday.AddDays(1),StartTime=TimeSpan.FromHours(23)},Now));
        Assert.Equal(status,reservation.Status);
    }

    [Fact]
    public void PastSchedulesAndStartedRecurringCyclesAreNotRepresentativeOccurrences()
    {
        var job = new Job {Id=1,JobType=JobType.SpecificShift};
        job.JobTimeSlots=[new(){Id=11,JobId=1,WorkDate=Monday.AddDays(-7),StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1}];
        Assert.Null(JobSearchSchedule.NextAvailableOccurrence(job,new(),Now));
        Assert.False(JobSearchSchedule.Matches(job,new(WorkDate:Monday.AddDays(-7)),Now));
        job.JobType=JobType.RecurringParttime;
        job.RecurringShifts=[new(){Id=12,JobId=1,StartDate=Monday.AddDays(-7),EndDate=Monday.AddDays(7),DaysOfWeek="[1]",StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=1}];
        Assert.False(JobSearchSchedule.Matches(job,new(WorkDate:Monday),Now));
    }
}

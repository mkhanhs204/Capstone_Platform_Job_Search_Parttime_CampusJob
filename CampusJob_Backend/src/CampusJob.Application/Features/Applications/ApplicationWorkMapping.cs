using CampusJob.Application.Features.Applications.DTOs;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Applications;

public static class ApplicationWorkMapping
{
    public static DateTime? AsUtc(DateTime? value) => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null;

    public static T WithWorkDetails<T>(this T dto, JobApplication application) where T : ApplicationWorkDetailsDto
    {
        var window = ApplicationWorkSchedule.GetWindowUtc(application);
        return dto with
        {
            JobType = ApplicationWorkSchedule.GetJobType(application),
            JobRecurringShiftId = application.JobRecurringShiftId,
            RecurringShiftName = application.JobRecurringShift?.ShiftName,
            RecurringDaysOfWeek = application.JobRecurringShift?.DaysOfWeek,
            RecurringStartDate = application.JobRecurringShift?.StartDate,
            RecurringEndDate = application.JobRecurringShift?.EndDate,
            WorkStartsAtUtc = window?.StartUtc, WorkEndsAtUtc = window?.EndUtc,
            Deadline = AsUtc(application.Job?.Deadline), IsRemote = application.Job?.IsRemote ?? false,
            SalaryType = application.Job?.SalaryType ?? SalaryType.Hourly
        };
    }
}

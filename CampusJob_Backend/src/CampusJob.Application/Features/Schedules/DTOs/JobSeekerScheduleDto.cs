namespace CampusJob.Application.Features.Schedules.DTOs;

public record TimeSlotItemDto(
    long TimeSlotId,
    string StartTime,
    string EndTime
);

public record WeeklyDayScheduleDto(
    string DayOfWeek,
    IReadOnlyList<TimeSlotItemDto> BusySlots
);

public record SpecificBusyDateItemDto(
    long Id,
    DateOnly BusyDate,
    long TimeSlotId,
    string StartTime,
    string EndTime,
    string? Note
);

public record JobSeekerScheduleOverviewDto(
    string JobSeekerId,
    IReadOnlyList<TimeSlotItemDto> AvailableGridSlots,
    IReadOnlyList<WeeklyDayScheduleDto> WeeklySchedule,
    IReadOnlyList<SpecificBusyDateItemDto> SpecificBusyDates,
    bool HasConfiguredWeeklySchedule = true
);

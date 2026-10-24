namespace CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule
{
    public record WeeklyDayBusySlotsInput
    {
        public string DayOfWeek { get; init; } = string.Empty;
        public IReadOnlyList<long> TimeSlotIds { get; init; } = Array.Empty<long>();
    }
    public record UpdateWeeklyScheduleCommand
    {
        public IReadOnlyList<WeeklyDayBusySlotsInput> Days { get; init; } = Array.Empty<WeeklyDayBusySlotsInput>();
    }
}

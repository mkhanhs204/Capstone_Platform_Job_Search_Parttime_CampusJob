namespace CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;

public record AddSpecificBusyDateCommand
{
    public DateOnly BusyDate { get; init; }
    public string StartTime { get; init; } = string.Empty;
    public string EndTime { get; init; } = string.Empty;
    public string? Note { get; init; }
}

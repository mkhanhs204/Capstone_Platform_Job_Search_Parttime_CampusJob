using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Schedules.Queries.GetMySchedule;

public class GetMyScheduleHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;

    public GetMyScheduleHandler(ICurrentUser currentUser, IJobSeekerRepository jobSeekerRepository)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
    }

    public async Task<Result<JobSeekerScheduleOverviewDto>> HandleAsync(GetMyScheduleQuery query, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var gridSlots = await _jobSeekerRepository.GetHourlyGridTimeSlotsAsync(cancellationToken);

        var weeklyRecords = await _jobSeekerRepository.GetWeeklySchedulesWithSlotsAsync(userId, cancellationToken);

        var specificDates = await _jobSeekerRepository.GetUpComingSpecificBusyDateAsync(userId, todayVn, cancellationToken);

        var gridSlotDtos = gridSlots.Select(ts => new TimeSlotItemDto(
            ts.Id,
            FormatTime(ts.StartTime),
            FormatTime(ts.EndTime))).ToList();

        var scheduleByDay = weeklyRecords.ToDictionary(s => s.DayOfWeek);
        var weeklyDtos = new List<WeeklyDayScheduleDto>();

        foreach (var day in Enum.GetValues<ScheduleDay>())
        {
            var dayName = day.ToString().ToUpperInvariant();
            if (scheduleByDay.TryGetValue(day, out var record))
            {
                var busySlots = record.JobSeekerBusySlots
                    .OrderBy(bs => bs.TimeSlot.StartTime)
                    .Select(bs => new TimeSlotItemDto(
                        bs.TimeSlotId,
                        FormatTime(bs.TimeSlot.StartTime),
                        FormatTime(bs.TimeSlot.EndTime)))
                    .ToList();
                weeklyDtos.Add(new WeeklyDayScheduleDto(dayName, busySlots));
            }
            else
            {
                weeklyDtos.Add(new WeeklyDayScheduleDto(dayName, Array.Empty<TimeSlotItemDto>()));
            }
        }

        var specificDateDtos = specificDates
            .Select(d => new SpecificBusyDateItemDto(
                d.Id,
                d.BusyDate,
                d.TimeSlotId,
                FormatTime(d.TimeSlot.StartTime),
                FormatTime(d.TimeSlot.EndTime),
                d.Note))
            .ToList();

        var overview = new JobSeekerScheduleOverviewDto(
            JobSeekerId: userId,
            AvailableGridSlots: gridSlotDtos,
            WeeklySchedule: weeklyDtos,
            SpecificBusyDates: specificDateDtos,
            HasConfiguredWeeklySchedule: weeklyRecords.Count > 0
        );

        return Result<JobSeekerScheduleOverviewDto>.Success(overview);
    }

    private static string FormatTime(TimeSpan time) =>
        time >= TimeSpan.FromHours(24) ? "24:00" : time.ToString(@"hh\:mm");
}

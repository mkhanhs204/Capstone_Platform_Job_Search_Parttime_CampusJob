using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule
{
    public class UpdateWeeklyScheduleHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobSeekerRepository _jobSeekerRepository;
        private readonly IUnitOfWork _unitOfWork;
        public UpdateWeeklyScheduleHandler(
            ICurrentUser currentUser,
            IJobSeekerRepository jobSeekerRepository,
            IUnitOfWork unitOfWork)
        {
            _currentUser = currentUser;
            _jobSeekerRepository = jobSeekerRepository;
            _unitOfWork = unitOfWork;
        }
        public async Task<Result<IReadOnlyList<WeeklyDayScheduleDto>>> HandleAsync(
            UpdateWeeklyScheduleCommand command,
            CancellationToken cancellationToken = default)
        {
            var userId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command);
            if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
                throw new AppException(ErrorCode.JobSeekerNotFound);
            // Kiểm tra mọi TimeSlotId đều thuộc lưới 60 phút hợp lệ 
            var validHourlySlots = await _jobSeekerRepository.GetHourlyGridTimeSlotsAsync(cancellationToken);
            var validSlotIds = validHourlySlots.Select(ts => ts.Id).ToHashSet();
            var allRequestedSlotIds = command.Days
                .SelectMany(d => d.TimeSlotIds ?? Array.Empty<long>())
                .Distinct()
                .ToList();
            if (allRequestedSlotIds.Any(id => !validSlotIds.Contains(id)))
                throw new AppException(ErrorCode.ScheduleInvalidTimeSlotIds);
            // Gom nhóm theo ScheduleDay và lưu vào DB
            var busySlotsByDay = new Dictionary<ScheduleDay, IReadOnlyList<long>>();
            foreach (var dayInput in command.Days)
            {
                var parsedDay = Enum.Parse<ScheduleDay>(dayInput.DayOfWeek.Trim(), ignoreCase: true);
                busySlotsByDay[parsedDay] = dayInput.TimeSlotIds ?? Array.Empty<long>();
            }
            await _jobSeekerRepository.ReplaceWeeklyScheduleAsync(userId, busySlotsByDay, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Đọc lại lịch tuần vừa lưu để trả về cho Client
            var updatedRecords = await _jobSeekerRepository.GetWeeklySchedulesWithSlotsAsync(userId, cancellationToken);
            var scheduleByDay = updatedRecords.ToDictionary(s => s.DayOfWeek);
            var resultList = new List<WeeklyDayScheduleDto>();
            foreach (var day in Enum.GetValues<ScheduleDay>())
            {
                var dayName = day.ToString().ToUpperInvariant();
                if (scheduleByDay.TryGetValue(day, out var record))
                {
                    var slots = record.JobSeekerBusySlots
                        .OrderBy(bs => bs.TimeSlot.StartTime)
                        .Select(bs => new TimeSlotItemDto(
                            bs.TimeSlotId,
                            FormatTime(bs.TimeSlot.StartTime),
                            FormatTime(bs.TimeSlot.EndTime)))
                        .ToList();
                    resultList.Add(new WeeklyDayScheduleDto(dayName, slots));
                }
                else
                {
                    resultList.Add(new WeeklyDayScheduleDto(dayName, Array.Empty<TimeSlotItemDto>()));
                }
            }
            return Result<IReadOnlyList<WeeklyDayScheduleDto>>.Success(resultList);
        }

        private static string FormatTime(TimeSpan time) =>
            time >= TimeSpan.FromHours(24) ? "24:00" : time.ToString(@"hh\:mm");
    }
}

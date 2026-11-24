using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;

public class AddSpecificBusyDateHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AddSpecificBusyDateHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<SpecificBusyDateItemDto>> HandleAsync(
        AddSpecificBusyDateCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var (startTime, endTime) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, todayVn);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Chặn trùng lặp hoặc giao khung giờ trên cùng ngày trước khi cấp phát TimeSlot
        var upcomingDates = await _jobSeekerRepository.GetUpComingSpecificBusyDateAsync(userId, command.BusyDate, cancellationToken);
        var hasOverlap = upcomingDates.Any(d =>
            d.BusyDate == command.BusyDate &&
            d.TimeSlot != null &&
            startTime < d.TimeSlot.EndTime &&
            endTime > d.TimeSlot.StartTime);
        if (hasOverlap)
            throw new AppException(ErrorCode.SpecificBusyDateAlreadyExists);

        // Lấy hoặc tạo mới TimeSlot ứng với cặp (startTime, endTime)
        var timeSlot = await _jobSeekerRepository.GetOrCreateTimeSlotAsync(startTime, endTime, cancellationToken);

        // Giữ kiểm tra trực tiếp theo TimeSlotId cho an toàn khi DB chưa load TimeSlot navigation
        if (await _jobSeekerRepository.SpecificBusyDateExistsAsync(userId, command.BusyDate, timeSlot.Id, cancellationToken))
            throw new AppException(ErrorCode.SpecificBusyDateAlreadyExists);

        var entity = new JobSeekerSpecificBusyDate
        {
            JobSeekerId = userId,
            BusyDate = command.BusyDate,
            TimeSlotId = timeSlot.Id,
            Note = string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim()
        };

        await _jobSeekerRepository.AddSpecificBusyDateAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = new SpecificBusyDateItemDto(
            Id: entity.Id,
            BusyDate: entity.BusyDate,
            TimeSlotId: timeSlot.Id,
            StartTime: FormatTime(startTime),
            EndTime: FormatTime(endTime),
            Note: entity.Note
        );

        return Result<SpecificBusyDateItemDto>.Success(dto);
    }

    private static string FormatTime(TimeSpan time) =>
        time >= TimeSpan.FromHours(24) ? "24:00" : time.ToString(@"hh\:mm");
}

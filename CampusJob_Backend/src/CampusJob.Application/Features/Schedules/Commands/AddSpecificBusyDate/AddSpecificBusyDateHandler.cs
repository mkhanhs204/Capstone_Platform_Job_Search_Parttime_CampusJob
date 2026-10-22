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

        // Lấy hoặc tạo mới TimeSlot ứng với cặp (startTime, endTime)
        var timeSlot = await _jobSeekerRepository.GetOrCreateTimeSlotAsync(startTime, endTime, cancellationToken);

        // Chặn trùng lặp trên cùng ngày của cùng JobSeeker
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
            StartTime: startTime.ToString(@"hh\:mm"),
            EndTime: endTime.ToString(@"hh\:mm"),
            Note: entity.Note
        );

        return Result<SpecificBusyDateItemDto>.Success(dto);
    }
}

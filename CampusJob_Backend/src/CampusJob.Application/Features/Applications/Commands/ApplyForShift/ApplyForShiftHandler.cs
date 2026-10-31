using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Applications.Commands.ApplyForShift;

public class ApplyForShiftHandler
{
    private readonly IApplicationRepository _applicationRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ApplyForShiftValidator _validator;

    public ApplyForShiftHandler(
        IApplicationRepository applicationRepository,
        IShiftRepository shiftRepository,
        IUnitOfWork unitOfWork,
        ApplyForShiftValidator validator)
    {
        _applicationRepository = applicationRepository;
        _shiftRepository = shiftRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<long>> HandleAsync(ApplyForShiftCommand command, CancellationToken cancellationToken = default)
    {
        _validator.Validate(command);

        var shift = await _shiftRepository.GetByIdAsync(command.JobTimeSlotId, cancellationToken);
        if (shift == null)
            throw new NotFoundException("JobTimeSlot", command.JobTimeSlotId);

        if (shift.Job is null || !JobPublicationRules.IsPublic(shift.Job, DateTime.UtcNow))
            throw new AppException(ErrorCode.JobNotFound);

        var alreadyApplied = await _applicationRepository.HasAlreadyAppliedAsync(command.JobSeekerId, command.JobTimeSlotId, cancellationToken);
        if (alreadyApplied)
            return Result<long>.Failure("You have already applied for this shift.");

        var application = new Domain.Entities.Application
        {
            JobSeekerId = command.JobSeekerId,
            JobTimeSlotId = command.JobTimeSlotId,
            JobId = shift.JobId,
            CoverLetter = command.CoverNote
        };

        // Neu lob co tieu chi loc AI, tu dong xep hang AIScreeningTask
        var nowUtc = DateTime.UtcNow;
        if (shift.Job.JobCandidateCriteria is { Count: > 0 })
        {
            application.AiScreeningTask = new AiScreeningTask
            {
                Status = AiScreeningTaskStatus.Pending,
                RetryCount = 0,
                CreatedAtUtc = nowUtc,
                UpdatedAtUtc = nowUtc
            };
        }

        await _applicationRepository.AddAsync(application, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<long>.Success(application.Id);
    }
}

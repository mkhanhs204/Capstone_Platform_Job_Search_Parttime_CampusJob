using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.SavedJobs.Commands.SaveJob;

public record SaveJobCommand(long JobId);

public class SaveJobHandler
{
    private readonly ISavedJobRepository _savedJobRepository;
    private readonly IJobRepository _jobRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public SaveJobHandler(
        ISavedJobRepository savedJobRepository,
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _savedJobRepository = savedJobRepository;
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(SaveJobCommand command, CancellationToken cancellationToken = default)
    {
        var jobSeekerId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(jobSeekerId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        // Idempotent check: nếu đã lưu rồi thì trả về thành công luôn
        var alreadySaved = await _savedJobRepository.ExistsAsync(command.JobId, jobSeekerId, cancellationToken);
        if (!alreadySaved)
        {
            var savedJob = new SavedJob
            {
                JobSeekerId = jobSeekerId,
                JobId = command.JobId,
                SavedAtUtc = DateTime.UtcNow
            };

            try
            {
                await _savedJobRepository.AddAsync(savedJob, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (AppException ex) when (ex.ErrorCode == ErrorCode.ConcurrencyConflict)
            {
                // Concurrent duplicate save for the same (JobSeekerId, JobId) is idempotent (DEF-PERF-001).
            }
            catch (Exception ex) when (IsDuplicateSaveConflict(ex))
            {
                // Raw DB duplicate key conflict for the same (job_id, jobseeker_id) is also idempotent.
            }
        }

        return Result<string>.Success("Job saved successfully.");
    }

    private static bool IsDuplicateSaveConflict(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            var msg = cur.Message;
            if (!string.IsNullOrEmpty(msg) &&
                (msg.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase) ||
                 msg.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase) ||
                 msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }
        return false;
    }
}

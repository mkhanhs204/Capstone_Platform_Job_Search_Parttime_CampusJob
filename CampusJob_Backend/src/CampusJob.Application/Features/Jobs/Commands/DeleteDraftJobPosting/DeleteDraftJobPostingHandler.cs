using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting;

public class DeleteDraftJobPostingHandler(
    ICurrentUser currentUser,
    IJobRepository jobRepository)
{
    public async Task<Result<DeleteDraftJobPostingResultDto>> HandleAsync(
        DeleteDraftJobPostingCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        JobPostingValidationRules.EnsurePositiveJobId(command.JobId);

        var job = await jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        if (job.Status != JobStatus.Draft)
            throw new AppException(ErrorCode.OnlyDraftJobCanBeDeleted);

        await jobRepository.DeleteAsync(job, cancellationToken);

        return Result<DeleteDraftJobPostingResultDto>.Success(new DeleteDraftJobPostingResultDto
        {
            JobId = job.Id,
            Message = "Draft job posting has been deleted."
        });
    }
}

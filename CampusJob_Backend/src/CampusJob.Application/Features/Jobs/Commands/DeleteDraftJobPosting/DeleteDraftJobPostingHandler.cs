using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting;

public class DeleteDraftJobPostingHandler(
    ICurrentUser currentUser,
    IJobRepository jobRepository,
    IFileStorage? storage = null,
    ILogger<DeleteDraftJobPostingHandler>? logger = null)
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

        var coverImageUrl = job.CoverImageUrl;
        await jobRepository.DeleteAsync(job, cancellationToken);

        if (!string.IsNullOrWhiteSpace(coverImageUrl) && storage is not null)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await storage.DeleteFileAsync(coverImageUrl, timeout.Token);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Unable to clean up cover image for deleted draft job {JobId}.", job.Id);
            }
        }

        return Result<DeleteDraftJobPostingResultDto>.Success(new DeleteDraftJobPostingResultDto
        {
            JobId = job.Id,
            Message = "Draft job posting has been deleted."
        });
    }
}

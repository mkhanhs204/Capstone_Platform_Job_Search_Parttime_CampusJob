using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.ManageJobCover;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Authorize(Policy = "RecruiterOnly")]
[Route("api/jobs/{jobId:long}/cover-image")]
public sealed class RecruiterJobCoverController(JobCoverHandler handler) : ControllerBase
{
    [HttpPut]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(JobCoverHandler.MaxFileSize + 32 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = JobCoverHandler.MaxFileSize + 32 * 1024)]
    public async Task<IActionResult> Upload(long jobId, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException("File", "Vui lòng chọn ảnh bìa hợp lệ.");

        await using var stream = file.OpenReadStream();
        var result = await handler.UploadWithModerationAsync(jobId, stream, file.ContentType, file.Length, cancellationToken);
        return Ok(new
        {
            coverImageUrl = result.CoverImageUrl,
            aiModerationStatus = result.AiModerationStatus,
            managerModerationStatus = result.ManagerModerationStatus,
            isHidden = result.IsHidden,
            moderationSummary = result.ModerationSummary
        });
    }

    [HttpDelete]
    public async Task<IActionResult> Remove(long jobId, CancellationToken cancellationToken)
    {
        await handler.RemoveAsync(jobId, cancellationToken);
        return NoContent();
    }
}

using CampusJob.API.Contracts.JobSeekers;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetWorkExperienceEvidenceAccess;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers/me/profile/work-experiences/{experienceId:long}/evidence")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
public sealed class WorkExperienceEvidenceController(UploadWorkExperienceEvidenceHandler upload,
    DeleteWorkExperienceEvidenceHandler delete, GetWorkExperienceEvidenceAccessHandler access) : ControllerBase
{
    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(WorkExperienceEvidenceValidator.MaxBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = WorkExperienceEvidenceValidator.MaxBytes + 64 * 1024)]
    [ProducesResponseType(typeof(WorkExperienceDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<WorkExperienceDto>> Upload(long experienceId, [FromForm] UploadWorkExperienceEvidenceRequest request, CancellationToken token)
    {
        await using var stream = request.File.OpenReadStream();
        var result = await upload.HandleAsync(new(experienceId, request.Version, stream, request.File.FileName, request.File.ContentType, request.File.Length), token);
        var item = result.Value.Evidence.MaxBy(e => e.Id)!;
        return CreatedAtAction(nameof(GetAccess), new { experienceId, evidenceId = item.Id }, result.Value);
    }
    [Authorize(Policy = "JobSeekerOnly")]
    [HttpDelete("{evidenceId:long}")]
    [ProducesResponseType(typeof(WorkExperienceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkExperienceDto>> Delete(long experienceId, long evidenceId, [FromQuery] Guid version, CancellationToken token)
        => Ok((await delete.HandleAsync(new(experienceId, evidenceId, version), token)).Value);

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("{evidenceId:long}/access")]
    [ProducesResponseType(typeof(WorkExperienceEvidenceAccessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<WorkExperienceEvidenceAccessDto>> GetAccess(long experienceId, long evidenceId, CancellationToken token)
        => Ok((await access.HandleAsync(new(experienceId, evidenceId), token)).Value);

    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("/api/Jobs/{jobId:long}/applications/{applicationId:long}/work-experiences/{experienceId:long}/evidence/{evidenceId:long}/access")]
    [ProducesResponseType(typeof(WorkExperienceEvidenceAccessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<WorkExperienceEvidenceAccessDto>> GetCandidateAccess(long jobId, long applicationId, long experienceId, long evidenceId, CancellationToken token)
        => Ok((await access.HandleRecruiterAsync(new(jobId, applicationId, experienceId, evidenceId), token)).Value);
}

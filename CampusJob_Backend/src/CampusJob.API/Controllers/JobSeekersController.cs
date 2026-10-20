using CampusJob.API.Contracts.JobSeekers;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdatePreferences;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPreferences;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers")]
public class JobSeekersController : ControllerBase
{
    private readonly GetMyProfileWorkspaceHandler _getMyProfileWorkspaceHandler;
    private readonly UpdateSelfIntroductionHandler _updateSelfIntroductionHandler;
    private readonly UploadPortfolioMediaHandler _uploadPortfolioMediaHandler;
    private readonly AddPortfolioLinkHandler _addPortfolioLinkHandler;
    private readonly ReorderPortfolioMediaHandler _reorderPortfolioMediaHandler;
    private readonly DeletePortfolioMediaHandler _deletePortfolioMediaHandler;
    private readonly GetMyPreferencesHandler _getMyPreferencesHandler;
    private readonly UpdateJobSeekerPreferencesHandler _updatePreferencesHandler;

    public JobSeekersController(
        GetMyProfileWorkspaceHandler getMyProfileWorkspaceHandler,
        UpdateSelfIntroductionHandler updateSelfIntroductionHandler,
        UploadPortfolioMediaHandler uploadPortfolioMediaHandler,
        AddPortfolioLinkHandler addPortfolioLinkHandler,
        ReorderPortfolioMediaHandler reorderPortfolioMediaHandler,
        DeletePortfolioMediaHandler deletePortfolioMediaHandler,
        GetMyPreferencesHandler getMyPreferencesHandler,
        UpdateJobSeekerPreferencesHandler updatePreferencesHandler)
    {
        _getMyProfileWorkspaceHandler = getMyProfileWorkspaceHandler;
        _updateSelfIntroductionHandler = updateSelfIntroductionHandler;
        _uploadPortfolioMediaHandler = uploadPortfolioMediaHandler;
        _addPortfolioLinkHandler = addPortfolioLinkHandler;
        _reorderPortfolioMediaHandler = reorderPortfolioMediaHandler;
        _deletePortfolioMediaHandler = deletePortfolioMediaHandler;
        _getMyPreferencesHandler = getMyPreferencesHandler;
        _updatePreferencesHandler = updatePreferencesHandler;
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("me/profile")]
    [ProducesResponseType(typeof(ProfileWorkspaceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProfileWorkspaceDto>> GetMyProfile(
        CancellationToken cancellationToken)
    {
        var result = await _getMyProfileWorkspaceHandler.HandleAsync(
            new GetMyProfileWorkspaceQuery(),
            cancellationToken);

        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("me/profile/self-introduction")]
    [ProducesResponseType(typeof(SelfIntroductionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SelfIntroductionDto>> UpdateMySelfIntroduction(
        [FromBody] UpdateSelfIntroductionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _updateSelfIntroductionHandler.HandleAsync(
            new UpdateSelfIntroductionCommand(request.SelfIntroduction),
            cancellationToken);

        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPost("me/profile/portfolio-media/files")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(PortfolioMediaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PortfolioMediaDto>> UploadPortfolioMedia(
        [FromForm] UploadPortfolioMediaRequest request,
        CancellationToken cancellationToken)
    {
        await using var fileStream = request.File.OpenReadStream();
        var result = await _uploadPortfolioMediaHandler.HandleAsync(
            new UploadPortfolioMediaCommand(
                fileStream,
                request.File.FileName,
                request.File.ContentType,
                request.File.Length,
                request.MediaType!.Value,
                request.Caption),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPost("me/profile/portfolio-media/links")]
    [ProducesResponseType(typeof(PortfolioMediaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PortfolioMediaDto>> AddPortfolioLink(
        [FromBody] AddPortfolioLinkRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _addPortfolioLinkHandler.HandleAsync(
            new AddPortfolioLinkCommand(request.Url, request.Caption),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("me/profile/portfolio-media/order")]
    [ProducesResponseType(typeof(IReadOnlyList<PortfolioMediaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<PortfolioMediaDto>>> ReorderPortfolioMedia(
        [FromBody] ReorderPortfolioMediaRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _reorderPortfolioMediaHandler.HandleAsync(
            new ReorderPortfolioMediaCommand(request.OrderedMediaIds),
            cancellationToken);

        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpDelete("me/profile/portfolio-media/{mediaId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePortfolioMedia(
        long mediaId,
        CancellationToken cancellationToken)
    {
        await _deletePortfolioMediaHandler.HandleAsync(
            new DeletePortfolioMediaCommand(mediaId),
            cancellationToken);

        return NoContent();
    }

    [HttpPut("{id}/profile")]
    public IActionResult UpdateProfile(string id)
    {
        return Ok(new { Id = id, Message = "JobSeeker profile updated" });
    }

    [HttpGet("{id}/schedule")]
    public IActionResult GetSchedule(string id)
    {
        return Ok(new { Id = id, Message = "JobSeeker schedule placeholder" });
    }



    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("me/preferences")]
    public async Task<IActionResult> GetMyPreferences(CancellationToken cancellationToken)
    {
        var result = await _getMyPreferencesHandler.HandleAsync(new GetMyPreferencesQuery(), cancellationToken);
        return Ok(result.Value);
    }
    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("me/preferences")]
    public async Task<IActionResult> UpdateMyPreferences(
        [FromBody] UpdateJobSeekerPreferencesCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updatePreferencesHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
}

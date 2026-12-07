using CampusJob.API.Contracts.JobSeekers;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateAddress;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCvAccess;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;
using CampusJob.Application.Features.JobSeekers.Queries.GetProfileSkillOptions;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetMyReviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers")]
public class JobSeekersController : ControllerBase
{
    private readonly GetMyProfileWorkspaceHandler _getMyProfileWorkspaceHandler;
    private readonly GetCurrentCvHandler _getCurrentCvHandler;
    private readonly UploadCvHandler _uploadCvHandler;
    private readonly DeleteCvHandler _deleteCvHandler;
    private readonly GetCurrentCvAccessHandler _getCurrentCvAccessHandler;
    private readonly GetMyPublicProfilePreviewHandler _getMyPublicProfilePreviewHandler;
    private readonly GetProfileSkillOptionsHandler _getProfileSkillOptionsHandler;
    private readonly UpdateProfileSkillsHandler _updateProfileSkillsHandler;
    private readonly UpdateSelfIntroductionHandler _updateSelfIntroductionHandler;
    private readonly UploadPortfolioMediaHandler _uploadPortfolioMediaHandler;
    private readonly AddPortfolioLinkHandler _addPortfolioLinkHandler;
    private readonly ReorderPortfolioMediaHandler _reorderPortfolioMediaHandler;
    private readonly DeletePortfolioMediaHandler _deletePortfolioMediaHandler;

    public JobSeekersController(
        GetMyProfileWorkspaceHandler getMyProfileWorkspaceHandler,
        UpdateSelfIntroductionHandler updateSelfIntroductionHandler,
        UploadPortfolioMediaHandler uploadPortfolioMediaHandler,
        AddPortfolioLinkHandler addPortfolioLinkHandler,
        ReorderPortfolioMediaHandler reorderPortfolioMediaHandler,
        DeletePortfolioMediaHandler deletePortfolioMediaHandler,
        GetProfileSkillOptionsHandler getProfileSkillOptionsHandler,
        UpdateProfileSkillsHandler updateProfileSkillsHandler,
        GetMyPublicProfilePreviewHandler getMyPublicProfilePreviewHandler,
        GetCurrentCvHandler getCurrentCvHandler,
        GetCurrentCvAccessHandler getCurrentCvAccessHandler,
        UploadCvHandler uploadCvHandler,
        DeleteCvHandler deleteCvHandler)
    {
        _getMyProfileWorkspaceHandler = getMyProfileWorkspaceHandler;
        _getCurrentCvHandler = getCurrentCvHandler;
        _uploadCvHandler = uploadCvHandler;
        _deleteCvHandler = deleteCvHandler;
        _getCurrentCvAccessHandler = getCurrentCvAccessHandler;
        _getMyPublicProfilePreviewHandler = getMyPublicProfilePreviewHandler;
        _getProfileSkillOptionsHandler = getProfileSkillOptionsHandler;
        _updateProfileSkillsHandler = updateProfileSkillsHandler;
        _updateSelfIntroductionHandler = updateSelfIntroductionHandler;
        _uploadPortfolioMediaHandler = uploadPortfolioMediaHandler;
        _addPortfolioLinkHandler = addPortfolioLinkHandler;
        _reorderPortfolioMediaHandler = reorderPortfolioMediaHandler;
        _deletePortfolioMediaHandler = deletePortfolioMediaHandler;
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
    [HttpGet("me/profile/cv")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(CurrentCvDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CurrentCvDto>> GetCurrentCv(CancellationToken cancellationToken)
    {
        var result = await _getCurrentCvHandler.HandleAsync(new GetCurrentCvQuery(), cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("me/profile/cv")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadCvValidator.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadCvValidator.MaxFileBytes + 64 * 1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(CurrentCvDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(CurrentCvDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CurrentCvDto>> UploadMyCv([FromForm] UploadCvRequest? request, CancellationToken cancellationToken)
    {
        await using var stream = request?.File?.OpenReadStream();
        var result = await _uploadCvHandler.HandleAsync(
            new UploadCvCommand(stream, request?.File?.FileName, request?.File?.ContentType, request?.File?.Length ?? 0), cancellationToken);
        return result.Value!.IsCreated
            ? CreatedAtAction(nameof(GetCurrentCv), result.Value.Cv)
            : Ok(result.Value.Cv);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("me/profile/cv/access")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(CvAccessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CvAccessDto>> GetCurrentCvAccess(
        CancellationToken cancellationToken, [FromQuery] bool download = false)
    {
        var result = await _getCurrentCvAccessHandler.HandleAsync(new GetCurrentCvAccessQuery(download), cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpDelete("me/profile/cv")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteMyCv(CancellationToken cancellationToken)
    {
        await _deleteCvHandler.HandleAsync(new DeleteCvCommand(), cancellationToken);
        return NoContent();
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("me/profile/preview")]
    [ProducesResponseType(typeof(PublicProfilePreviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicProfilePreviewDto>> GetMyPublicProfilePreview(
        CancellationToken cancellationToken)
    {
        var result = await _getMyPublicProfilePreviewHandler.HandleAsync(
            new GetMyPublicProfilePreviewQuery(), cancellationToken);

        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("me/reviews")]
    [ProducesResponseType(typeof(MyReviewsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<MyReviewsResponseDto>> GetMyReviews(
        [FromServices] GetMyReviewsHandler handler,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(
            new GetMyReviewsQuery(pageNumber, pageSize, statusFilter),
            cancellationToken);

        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("me/profile/skills/options")]
    [ProducesResponseType(typeof(IReadOnlyList<SkillOptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SkillOptionDto>>> GetProfileSkillOptions(
        CancellationToken cancellationToken)
    {
        var result = await _getProfileSkillOptionsHandler.HandleAsync(
            new GetProfileSkillOptionsQuery(),
            cancellationToken);

        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("me/profile/skills")]
    [ProducesResponseType(typeof(IReadOnlyList<ProfileSkillDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ProfileSkillDto>>> UpdateMySkills(
        [FromBody] UpdateProfileSkillsCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updateProfileSkillsHandler.HandleAsync(command, cancellationToken);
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
        [FromBody] UpdateSelfIntroductionCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updateSelfIntroductionHandler.HandleAsync(
            command,
            cancellationToken);

        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPost("me/profile/portfolio-media/files")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadPortfolioMediaValidator.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadPortfolioMediaValidator.MaxFileBytes + 64 * 1024)]
    [ProducesResponseType(typeof(PortfolioMediaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PortfolioMediaDto>> UploadPortfolioMedia(
        [FromForm] UploadPortfolioMediaRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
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
            idempotencyKey,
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
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PortfolioMediaDto>> AddPortfolioLink(
        [FromBody] AddPortfolioLinkCommand command,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _addPortfolioLinkHandler.HandleAsync(
            command,
            idempotencyKey,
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
        [FromBody] ReorderPortfolioMediaCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _reorderPortfolioMediaHandler.HandleAsync(
            command,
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

    /// <summary>Cập nhật địa chỉ sinh sống và tọa độ của sinh viên (dùng cho thuật toán Matching).</summary>
    [HttpPut("address")]
    [HttpPut("me/address")]
    [ProducesResponseType(typeof(AddressDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AddressDto>> UpdateAddress(
        [FromBody] UpdateAddressCommand command,
        [FromServices] UpdateAddressHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(new { message = result.Error });
        return Ok(result.Value);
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
}

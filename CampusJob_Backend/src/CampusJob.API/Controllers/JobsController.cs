using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion;
using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;
using CampusJob.Application.Features.Jobs.Commands.RejectCandidate;
using CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow;
using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;
using CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;
using CampusJob.Application.Features.Jobs.Commands.CloseJobPosting;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;
using CampusJob.Application.Features.Jobs.Queries.GetFeaturedJobs;
using CampusJob.Application.Features.Jobs.Queries.GetJobCandidates;
using CampusJob.Application.Features.Jobs.Queries.GetJobCriteria;
using CampusJob.Application.Features.Jobs.Queries.GetJobDetail;
using CampusJob.Application.Features.Jobs.Queries.GetJobsList;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateCvAccess;
using CampusJob.Application.Features.Applications.DTOs;
using CampusJob.Application.Features.CandidateEvaluations.Commands.ProcessAiScreeningTasks;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JobsController : ControllerBase
{
    private readonly CreateJobPostingHandler _createJobPostingHandler;
    private readonly GetRecruiterJobsHandler _getRecruiterJobsHandler;
    private readonly GetRecruiterJobDetailHandler _getRecruiterJobDetailHandler;
    private readonly UpdateJobPostingHandler _updateJobPostingHandler;
    private readonly UpdateJobVisibilityHandler _updateJobVisibilityHandler;
    private readonly CloseJobPostingHandler _closeJobPostingHandler;
    private readonly GetJobDetailHandler _getJobDetailHandler;
    private readonly GetFeaturedJobsHandler _getFeaturedJobsHandler;
    private readonly GetJobCandidatesHandler _getJobCandidatesHandler;
    private readonly GetRecruiterCandidateDetailHandler _getRecruiterCandidateDetailHandler;
    private readonly GetRecruiterCandidateCvAccessHandler _getCandidateCvAccessHandler;
    private readonly GetCandidateHistoricalReviewsHandler _getCandidateHistoricalReviewsHandler;
    private readonly SendJobOfferHandler _sendJobOfferHandler;
    private readonly RejectCandidateHandler _rejectCandidateHandler;
    private readonly ConfirmJobCompletionHandler _confirmJobCompletionHandler;
    private readonly ReportCandidateNoShowHandler _reportCandidateNoShowHandler;
    private readonly SubmitCandidateReviewHandler _submitCandidateReviewHandler;
    private readonly GetJobsListHandler _getJobsListHandler;
    private readonly GetJobCriteriaHandler _getJobCriteriaHandler;
    private readonly UpdateJobCriteriaHandler _updateJobCriteriaHandler;

    public JobsController(CreateJobPostingHandler createJobPostingHandler, GetRecruiterJobsHandler getRecruiterJobsHandler,
        GetRecruiterJobDetailHandler getRecruiterJobDetailHandler, UpdateJobPostingHandler updateJobPostingHandler, UpdateJobVisibilityHandler updateJobVisibilityHandler, CloseJobPostingHandler closeJobPostingHandler, GetJobDetailHandler getJobDetailHandler,
        GetFeaturedJobsHandler getFeaturedJobsHandler, GetJobCandidatesHandler getJobCandidatesHandler, GetRecruiterCandidateDetailHandler getRecruiterCandidateDetailHandler,
        GetCandidateHistoricalReviewsHandler getCandidateHistoricalReviewsHandler, SendJobOfferHandler sendJobOfferHandler,
         RejectCandidateHandler rejectCandidateHandler, ConfirmJobCompletionHandler confirmJobCompletionHandler, ReportCandidateNoShowHandler reportCandidateNoShowHandler, SubmitCandidateReviewHandler submitCandidateReviewHandler,
        GetJobsListHandler getJobsListHandler, GetJobCriteriaHandler getJobCriteriaHandler, UpdateJobCriteriaHandler updateJobCriteriaHandler,
        GetRecruiterCandidateCvAccessHandler getCandidateCvAccessHandler)
    {
        _createJobPostingHandler = createJobPostingHandler;
        _getRecruiterJobsHandler = getRecruiterJobsHandler;
        _getRecruiterJobDetailHandler = getRecruiterJobDetailHandler;
        _updateJobPostingHandler = updateJobPostingHandler;
        _updateJobVisibilityHandler = updateJobVisibilityHandler;
        _closeJobPostingHandler = closeJobPostingHandler;
        _getJobDetailHandler = getJobDetailHandler;
        _getFeaturedJobsHandler = getFeaturedJobsHandler;
        _getJobCandidatesHandler = getJobCandidatesHandler;
        _getRecruiterCandidateDetailHandler = getRecruiterCandidateDetailHandler;
        _getCandidateHistoricalReviewsHandler = getCandidateHistoricalReviewsHandler;
        _sendJobOfferHandler = sendJobOfferHandler;
        _rejectCandidateHandler = rejectCandidateHandler;
        _confirmJobCompletionHandler = confirmJobCompletionHandler;
        _reportCandidateNoShowHandler = reportCandidateNoShowHandler;
        _submitCandidateReviewHandler = submitCandidateReviewHandler;
        _getJobsListHandler = getJobsListHandler;
        _getJobCriteriaHandler = getJobCriteriaHandler;
        _updateJobCriteriaHandler = updateJobCriteriaHandler;
        _getCandidateCvAccessHandler = getCandidateCvAccessHandler;
    }
    [HttpGet("{jobId:long}/applications/{applicationId:long}/cv/access")]
    [Authorize(Policy = "RecruiterOnly")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ApplicationCvAccessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApplicationCvAccessDto>> GetCandidateCvAccess(long jobId, long applicationId,
        [FromQuery] bool download = false, CancellationToken cancellationToken = default)
    {
        var result = await _getCandidateCvAccessHandler.HandleAsync(new(jobId, applicationId, download), cancellationToken);
        return Ok(result.Value);
    }

    //[HttpGet]
    //public IActionResult GetJobs([FromQuery] string? category, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    //{
    //    return Ok(new { Page = page, PageSize = pageSize, Items = Array.Empty<object>() });
    //}

    //[HttpGet("{id:long}")]
    //public IActionResult GetJob(long id)
    //{
    //    return Ok(new { Id = id, Title = "Sample Job" });
    //}

    // POST /api/jobs
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateJob([FromBody] CreateJobPostingCommand command, CancellationToken cancellationToken)
    {
        var result = await _createJobPostingHandler.HandleAsync(command, cancellationToken);
        var data = result.Value;
        return StatusCode(StatusCodes.Status201Created, new
        {
            data.JobId,
            data.Status,
            data.AiModerationStatus,
            data.ManagerModerationStatus,
            data.QuotaConsumed,
            Message = !data.QuotaConsumed
                ? "Job posting saved as draft. No posting quota was consumed."
                : data.AiModerationStatus == "PENDING" && data.ManagerModerationStatus == "PENDING"
                    ? "Job posting created and held for AI content and image moderation. 1 posting quota was deducted."
                : data.ManagerModerationStatus == "PENDING"
                    ? "Job posting submitted for manager review. 1 posting quota was deducted."
                    : "Job posting published successfully. 1 posting quota was deducted."
        });
    }

    // GET /api/jobs/my-jobs
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("my-jobs")]
    [ProducesResponseType(typeof(PaginatedResult<RecruiterJobSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginatedResult<RecruiterJobSummaryDto>>> GetMyJobs([FromQuery] GetRecruiterJobsQuery query, CancellationToken cancellationToken = default)
    {
        var result = await _getRecruiterJobsHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    // GET /api/jobs/{id:long}/manage 
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{id:long}/manage")]
    [ProducesResponseType(typeof(RecruiterJobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecruiterJobDetailDto>> GetMyJobDetail(long id, CancellationToken cancellationToken)
    {
        var query = new GetRecruiterJobDetailQuery
        {
            JobId = id
        };

        var result = await _getRecruiterJobDetailHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    // Put /api/jobs/{id:long}
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(RecruiterJobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RecruiterJobDetailDto>> UpdateJob(
        [FromRoute] long id,
        [FromBody] UpdateJobPostingCommand command,
        CancellationToken cancellationToken)
    {
        var finalCommand = command with { JobId = id };
        var result = await _updateJobPostingHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }

    // PATCH /api/jobs/{id:long}/visibility
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPatch("{id:long}/visibility")]
    [ProducesResponseType(typeof(JobVisibilityResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobVisibilityResultDto>> UpdateVisibility(
        [FromRoute] long id,
        [FromBody] UpdateJobVisibilityCommand command,
        CancellationToken cancellationToken)
    {
        var finalCommand = command with { JobId = id };
        var result = await _updateJobVisibilityHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }

    // POST /api/jobs/{id:long}/close
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{id:long}/close")]
    [ProducesResponseType(typeof(CloseJobPostingResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CloseJobPostingResultDto>> CloseJob(
        [FromRoute] long id,
        CancellationToken cancellationToken = default)
    {
        var result = await _closeJobPostingHandler.HandleAsync(new CloseJobPostingCommand(id), cancellationToken);
        return Ok(result.Value);
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "RecruiterOnly")]
    [ProducesResponseType(typeof(CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting.DeleteDraftJobPostingResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting.DeleteDraftJobPostingResultDto>> DeleteDraftJob(
        [FromRoute] long id,
        [FromServices] CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting.DeleteDraftJobPostingHandler deleteDraftJobPostingHandler,
        CancellationToken cancellationToken = default)
    {
        var result = await deleteDraftJobPostingHandler.HandleAsync(
            new CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting.DeleteDraftJobPostingCommand(id),
            cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("featured")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<JobSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<JobSummaryDto>>> GetFeaturedJobs(
        [FromQuery] int limit = 6,
        CancellationToken cancellationToken = default)
    {
        var result = await _getFeaturedJobsHandler.HandleAsync(new GetFeaturedJobsQuery(limit), cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:long}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(JobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobDetailDto>> GetJobDetail(
        long id,
        CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var viewerKey = User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId)
            ? $"u:{userId}"
            : $"g:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{HttpContext?.Connection.RemoteIpAddress}|{Request?.Headers.UserAgent}")))}";

        var result = await _getJobDetailHandler.HandleAsync(new GetJobDetailQuery(id, viewerKey), cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{jobId:long}/candidates")]
    [ProducesResponseType(typeof(PaginatedResult<RecruiterCandidateSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaginatedResult<RecruiterCandidateSummaryDto>>> GetJobCandidates(
        [FromRoute] long jobId,
        [FromQuery] GetJobCandidatesQuery query,
        CancellationToken cancellationToken = default)
    {
        var finalQuery = query with { JobId = jobId };
        var result = await _getJobCandidatesHandler.HandleAsync(finalQuery, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{jobId:long}/applications/{applicationId:long}")]
    [ProducesResponseType(typeof(RecruiterCandidateDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecruiterCandidateDetailDto>> GetCandidateApplicationDetail(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        CancellationToken cancellationToken = default)
    {
        var query = new GetRecruiterCandidateDetailQuery(jobId, applicationId);
        var result = await _getRecruiterCandidateDetailHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/re-evaluate-ai")]
    [ProducesResponseType(typeof(RecruiterCandidateDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecruiterCandidateDetailDto>> ReEvaluateCandidateAi(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromServices] ProcessAiScreeningTasksHandler processAiScreeningTasksHandler,
        CancellationToken cancellationToken = default)
    {
        var query = new GetRecruiterCandidateDetailQuery(jobId, applicationId);
        await _getRecruiterCandidateDetailHandler.HandleAsync(query, cancellationToken);

        await processAiScreeningTasksHandler.ReEvaluateApplicationAsync(applicationId, cancellationToken);

        var refreshed = await _getRecruiterCandidateDetailHandler.HandleAsync(query, cancellationToken);
        return Ok(refreshed.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{jobId:long}/applications/{applicationId:long}/candidate-reviews")]
    [ProducesResponseType(typeof(CandidateHistoricalReviewsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CandidateHistoricalReviewsResponseDto>> GetCandidateHistoricalReviews(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetCandidateHistoricalReviewsQuery(jobId, applicationId, pageNumber, pageSize);
        var result = await _getCandidateHistoricalReviewsHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/offer")]
    [ProducesResponseType(typeof(CandidateDecisionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> SendJobOffer(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        CancellationToken cancellationToken = default)
    {
        var command = new SendJobOfferCommand(jobId, applicationId);
        var result = await _sendJobOfferHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/reject")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> RejectCandidate(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromBody] RejectCandidateCommand? command = null,
        CancellationToken cancellationToken = default)
    {
        var finalCommand = (command ?? new RejectCandidateCommand()) with
        {
            JobId = jobId,
            ApplicationId = applicationId,
        };

        var result = await _rejectCandidateHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/complete")]
    [ProducesResponseType(typeof(CandidateDecisionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> ConfirmJobCompletion(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        CancellationToken cancellationToken = default)
    {
        var command = new ConfirmJobCompletionCommand(jobId, applicationId);
        var result = await _confirmJobCompletionHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/no-show")]
    [ProducesResponseType(typeof(CandidateDecisionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> ReportCandidateNoShow(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromBody] ReportCandidateNoShowCommand command,
        CancellationToken cancellationToken = default)
    {
        var finalCommand = command with
        {
            JobId = jobId,
            ApplicationId = applicationId
        };
        var result = await _reportCandidateNoShowHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/review")]
    [ProducesResponseType(typeof(CandidateApplicationReviewDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateApplicationReviewDto>> SubmitCandidateReview(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromBody] SubmitCandidateReviewCommand command,
        CancellationToken cancellationToken = default)
    {
        var finalCommand = command with
        {
            JobId = jobId,
            ApplicationId = applicationId
        };
        var result = await _submitCandidateReviewHandler.HandleAsync(finalCommand, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }


    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaginatedResult<JobSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResult<JobSummaryDto>>> GetJobs(
        [FromQuery] GetJobsListQuery query,
        CancellationToken cancellationToken = default)
    {
        var result = await _getJobsListHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{jobId:long}/criteria")]
    [ProducesResponseType(typeof(JobCriteriaManagementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobCriteriaManagementDto>> GetJobCriteria(
        [FromRoute] long jobId,
        CancellationToken cancellationToken = default)
    {
        var result = await _getJobCriteriaHandler.HandleAsync(new GetJobCriteriaQuery(jobId), cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "RecruiterOnly")]
    [HttpPut("{jobId:long}/criteria")]
    [ProducesResponseType(typeof(JobCriteriaManagementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<JobCriteriaManagementDto>> UpdateJobCriteria(
        [FromRoute] long jobId,
        [FromBody] UpdateJobCriteriaCommand command,
        CancellationToken cancellationToken = default)
    {
        var finalCommand = command with { JobId = jobId };
        var result = await _updateJobCriteriaHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }
}

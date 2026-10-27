using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "RECRUITER")]
public class RecruitersController : ControllerBase
{
    private readonly GetRecruiterQuotaHandler _getRecruiterQuotaHandler;
    private readonly GetRecruiterQuotaHistoryHandler _getRecruiterQuotaHistoryHandler;
    private readonly DeductPostingQuotaHandler _deductPostingQuotaHandler;

    public RecruitersController(
        GetRecruiterQuotaHandler getRecruiterQuotaHandler,
        GetRecruiterQuotaHistoryHandler getRecruiterQuotaHistoryHandler,
        DeductPostingQuotaHandler deductPostingQuotaHandler)
    {
        _getRecruiterQuotaHandler = getRecruiterQuotaHandler;
        _getRecruiterQuotaHistoryHandler = getRecruiterQuotaHistoryHandler;
        _deductPostingQuotaHandler = deductPostingQuotaHandler;
    }

    [AllowAnonymous]
    [HttpGet("{id}/profile")]
    public IActionResult GetProfile(string id)
    {
        return Ok(new { Id = id, Message = "Recruiter profile placeholder" });
    }

    /// <summary>View Remaining Posting Quota – xem số lượt đăng tin còn lại của NTD (UC-62).</summary>
    [HttpGet("me/quota")]
    public async Task<ActionResult<RecruiterQuotaDto>> GetQuota(CancellationToken cancellationToken)
    {
        var result = await _getRecruiterQuotaHandler.HandleAsync(new GetRecruiterQuotaQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử biến động hạn mức đăng tin (Credit History / Sổ cái) của NTD (UC-62).</summary>
    [HttpGet("me/quota/history")]
    public async Task<ActionResult<PaginatedResult<RecruiterQuotaLedgerDto>>> GetQuotaHistory(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _getRecruiterQuotaHistoryHandler.HandleAsync(
            new GetRecruiterQuotaHistoryQuery(pageNumber, pageSize),
            cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Khấu trừ hạn mức đăng tin khi đăng bài tuyển dụng (BR-02, BR-03).</summary>
    [HttpPost("me/quota/deduct")]
    public async Task<IActionResult> DeductQuota(
        [FromBody] DeductPostingQuotaCommand command,
        CancellationToken cancellationToken)
    {
        await _deductPostingQuotaHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Success = true, Message = "Quota deducted and ledger recorded successfully." });
    }
}

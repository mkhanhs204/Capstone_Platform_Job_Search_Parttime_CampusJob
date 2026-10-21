using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

public record DeductQuotaRequest(long JobId, bool IsUrgent = false);

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "RECRUITER")]
public class RecruitersController : ControllerBase
{
    private readonly GetRecruiterQuotaHandler _getRecruiterQuotaHandler;
    private readonly GetRecruiterQuotaHistoryHandler _getRecruiterQuotaHistoryHandler;
    private readonly GetTransactionHistoryHandler _getTransactionHistoryHandler;
    private readonly DeductPostingQuotaHandler _deductPostingQuotaHandler;
    private readonly ICurrentUser _currentUser;

    public RecruitersController(
        GetRecruiterQuotaHandler getRecruiterQuotaHandler,
        GetRecruiterQuotaHistoryHandler getRecruiterQuotaHistoryHandler,
        GetTransactionHistoryHandler getTransactionHistoryHandler,
        DeductPostingQuotaHandler deductPostingQuotaHandler,
        ICurrentUser currentUser)
    {
        _getRecruiterQuotaHandler = getRecruiterQuotaHandler;
        _getRecruiterQuotaHistoryHandler = getRecruiterQuotaHistoryHandler;
        _getTransactionHistoryHandler = getTransactionHistoryHandler;
        _deductPostingQuotaHandler = deductPostingQuotaHandler;
        _currentUser = currentUser;
    }

    [AllowAnonymous]
    [HttpGet("{id}/profile")]
    public IActionResult GetProfile(string id)
    {
        return Ok(new { Id = id, Message = "Recruiter profile placeholder" });
    }

    /// <summary>View Remaining Posting Quota – xem số lượt đăng tin còn lại của NTD (UC-62).</summary>
    [HttpGet("me/quota")]
    [HttpGet("{id}/quota")]
    public async Task<ActionResult<RecruiterQuotaDto>> GetQuota(string? id, CancellationToken cancellationToken)
    {
        var recruiterId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(recruiterId))
            return Unauthorized();

        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != recruiterId)
            return Forbid();

        var result = await _getRecruiterQuotaHandler.HandleAsync(new GetRecruiterQuotaQuery(recruiterId), cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử biến động hạn mức đăng tin (Credit History / Sổ cái) của NTD (UC-62).</summary>
    [HttpGet("me/quota/history")]
    [HttpGet("{id}/quota/history")]
    public async Task<ActionResult<IReadOnlyList<RecruiterQuotaLedgerDto>>> GetQuotaHistory(string? id, CancellationToken cancellationToken)
    {
        var recruiterId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(recruiterId))
            return Unauthorized();

        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != recruiterId)
            return Forbid();

        var result = await _getRecruiterQuotaHistoryHandler.HandleAsync(new GetRecruiterQuotaHistoryQuery(recruiterId), cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>View Transaction History – xem lịch sử giao dịch mua gói và thanh toán của NTD (UC-63).</summary>
    [HttpGet("me/transactions")]
    [HttpGet("{id}/transactions")]
    public async Task<ActionResult<IReadOnlyList<TransactionHistoryItemDto>>> GetTransactions(
        string? id,
        [FromQuery] PaymentStatus? status,
        [FromQuery] DateTime? fromDateUtc,
        [FromQuery] DateTime? toDateUtc,
        CancellationToken cancellationToken)
    {
        var recruiterId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(recruiterId))
            return Unauthorized();

        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != recruiterId)
            return Forbid();

        var query = new GetTransactionHistoryQuery(recruiterId, status, fromDateUtc, toDateUtc);
        var result = await _getTransactionHistoryHandler.HandleAsync(query, cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Khấu trừ hạn mức đăng tin khi đăng bài tuyển dụng (BR-02, BR-03).</summary>
    [HttpPost("me/quota/deduct")]
    [HttpPost("{id}/quota/deduct")]
    public async Task<IActionResult> DeductQuota(
        string? id,
        [FromBody] DeductQuotaRequest request,
        CancellationToken cancellationToken)
    {
        var recruiterId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(recruiterId))
            return Unauthorized();

        if (!string.IsNullOrWhiteSpace(id) && id != "me" && id != recruiterId)
            return Forbid();

        var command = new DeductPostingQuotaCommand(recruiterId, request.JobId, request.IsUrgent);
        var result = await _deductPostingQuotaHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(new { Success = true, Message = "Quota deducted and ledger recorded successfully." });
    }
}

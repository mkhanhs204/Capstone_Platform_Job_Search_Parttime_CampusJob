using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

public record DeductQuotaRequest(long JobId, bool IsUrgent = false);

[ApiController]
[Route("api/[controller]")]
public class RecruitersController : ControllerBase
{
    private readonly GetRecruiterQuotaHandler _getRecruiterQuotaHandler;
    private readonly GetRecruiterQuotaHistoryHandler _getRecruiterQuotaHistoryHandler;
    private readonly GetTransactionHistoryHandler _getTransactionHistoryHandler;
    private readonly DeductPostingQuotaHandler _deductPostingQuotaHandler;

    public RecruitersController(
        GetRecruiterQuotaHandler getRecruiterQuotaHandler,
        GetRecruiterQuotaHistoryHandler getRecruiterQuotaHistoryHandler,
        GetTransactionHistoryHandler getTransactionHistoryHandler,
        DeductPostingQuotaHandler deductPostingQuotaHandler)
    {
        _getRecruiterQuotaHandler = getRecruiterQuotaHandler;
        _getRecruiterQuotaHistoryHandler = getRecruiterQuotaHistoryHandler;
        _getTransactionHistoryHandler = getTransactionHistoryHandler;
        _deductPostingQuotaHandler = deductPostingQuotaHandler;
    }

    [HttpGet("{id}/profile")]
    public IActionResult GetProfile(string id)
    {
        return Ok(new { Id = id, Message = "Recruiter profile placeholder" });
    }

    /// <summary>View Remaining Posting Quota – xem số lượt đăng tin còn lại của NTD (UC-62).</summary>
    [HttpGet("{id}/quota")]
    public async Task<ActionResult<RecruiterQuotaDto>> GetQuota(string id, CancellationToken cancellationToken)
    {
        var result = await _getRecruiterQuotaHandler.HandleAsync(new GetRecruiterQuotaQuery(id), cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử biến động hạn mức đăng tin (Credit History / Sổ cái) của NTD (UC-62).</summary>
    [HttpGet("{id}/quota/history")]
    public async Task<ActionResult<IReadOnlyList<RecruiterQuotaLedgerDto>>> GetQuotaHistory(string id, CancellationToken cancellationToken)
    {
        var result = await _getRecruiterQuotaHistoryHandler.HandleAsync(new GetRecruiterQuotaHistoryQuery(id), cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>View Transaction History – xem lịch sử giao dịch mua gói và thanh toán của NTD (UC-63).</summary>
    [HttpGet("{id}/transactions")]
    public async Task<ActionResult<IReadOnlyList<TransactionHistoryItemDto>>> GetTransactions(
        string id,
        [FromQuery] PaymentStatus? status,
        [FromQuery] DateTime? fromDateUtc,
        [FromQuery] DateTime? toDateUtc,
        CancellationToken cancellationToken)
    {
        var query = new GetTransactionHistoryQuery(id, status, fromDateUtc, toDateUtc);
        var result = await _getTransactionHistoryHandler.HandleAsync(query, cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Khấu trừ hạn mức đăng tin khi đăng bài tuyển dụng (BR-02, BR-03).</summary>
    [HttpPost("{id}/quota/deduct")]
    public async Task<IActionResult> DeductQuota(
        string id,
        [FromBody] DeductQuotaRequest request,
        CancellationToken cancellationToken)
    {
        var command = new DeductPostingQuotaCommand(id, request.JobId, request.IsUrgent);
        var result = await _deductPostingQuotaHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(new { Success = true, Message = "Quota deducted and ledger recorded successfully." });
    }
}

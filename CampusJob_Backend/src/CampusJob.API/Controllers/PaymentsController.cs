using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Payments.Commands.CancelPayment;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly PurchasePackageHandler _purchasePackageHandler;
    private readonly GetPaymentStatusHandler _getPaymentStatusHandler;
    private readonly CancelPaymentHandler _cancelPaymentHandler;
    private readonly ProcessWebhookHandler _processWebhookHandler;
    private readonly GetTransactionHistoryHandler _getTransactionHistoryHandler;

    public PaymentsController(
        PurchasePackageHandler purchasePackageHandler,
        GetPaymentStatusHandler getPaymentStatusHandler,
        CancelPaymentHandler cancelPaymentHandler,
        ProcessWebhookHandler processWebhookHandler,
        GetTransactionHistoryHandler getTransactionHistoryHandler)
    {
        _purchasePackageHandler = purchasePackageHandler;
        _getPaymentStatusHandler = getPaymentStatusHandler;
        _cancelPaymentHandler = cancelPaymentHandler;
        _processWebhookHandler = processWebhookHandler;
        _getTransactionHistoryHandler = getTransactionHistoryHandler;
    }

    /// <summary>Tạo phiên thanh toán mua gói đăng tin (UC-59).</summary>
    [HttpPost("create-checkout")]
    public async Task<ActionResult<PurchasePackageResponseDto>> CreateCheckoutSession(
        [FromBody] PurchasePackageCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _purchasePackageHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Kiểm tra trạng thái đơn hàng thanh toán theo orderCode.</summary>
    [HttpGet("{orderCode:long}/status")]
    public async Task<ActionResult<PaymentStatusDto>> GetPaymentStatus(
        long orderCode,
        CancellationToken cancellationToken)
    {
        var result = await _getPaymentStatusHandler.HandleAsync(new GetPaymentStatusQuery(orderCode), cancellationToken);
        if (result.IsFailure)
            return NotFound(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Xem lịch sử giao dịch thanh toán gói của nhà tuyển dụng (UC-63).</summary>
    [HttpGet("history")]
    public async Task<ActionResult<IReadOnlyList<TransactionHistoryItemDto>>> GetTransactionHistory(
        [FromQuery] string recruiterId,
        [FromQuery] PaymentStatus? status,
        [FromQuery] DateTime? fromDateUtc,
        [FromQuery] DateTime? toDateUtc,
        CancellationToken cancellationToken)
    {
        var query = new GetTransactionHistoryQuery(recruiterId, status, fromDateUtc, toDateUtc);
        var result = await _getTransactionHistoryHandler.HandleAsync(query, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(result.Value);
    }

    /// <summary>Hủy giao dịch thanh toán đang ở trạng thái Pending.</summary>
    [HttpPost("{orderCode:long}/cancel")]
    public async Task<IActionResult> CancelPayment(
        long orderCode,
        CancellationToken cancellationToken)
    {
        var result = await _cancelPaymentHandler.HandleAsync(new CancelPaymentCommand(orderCode), cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(new { Success = true, Message = "Payment cancelled." });
    }

    /// <summary>Giả lập thanh toán thành công (hỗ trợ kiểm thử khi chưa kết nối PayOS thật).</summary>
    [HttpPost("{orderCode:long}/simulate-success")]
    public async Task<IActionResult> SimulatePaymentSuccess(
        long orderCode,
        CancellationToken cancellationToken)
    {
        var command = new ProcessWebhookCommand(orderCode, IsSuccess: true);
        var result = await _processWebhookHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(new { Message = result.Error });

        return Ok(new { Success = true, Message = "Payment marked as PAID and quota credited." });
    }
}

using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using Microsoft.AspNetCore.Mvc;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Enums;

namespace CampusJob.API.Webhooks;

[ApiController]
[Route("api/webhooks/payos")]
public class PayOSWebhookController : ControllerBase
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ProcessWebhookHandler _processWebhookHandler;
    private readonly ILogger<PayOSWebhookController> _logger;
    private readonly ISystemAudit? _audit;

    public PayOSWebhookController(
        IPaymentGateway paymentGateway,
        ProcessWebhookHandler processWebhookHandler,
        ILogger<PayOSWebhookController> logger,
        ISystemAudit? audit = null)
    {
        _paymentGateway = paymentGateway;
        _processWebhookHandler = processWebhookHandler;
        _logger = logger;
        _audit = audit;
    }

    [HttpPost]
    public async Task<IActionResult> HandleWebhook([FromBody] JsonElement payload, [FromHeader(Name = "x-payos-signature")] string? signature)
    {
        using var providerScope = AuditLog.Begin((AuditLog.Current ?? new()) with { ActorId = null, ActorName = null, Source = "PayOS" });
        _logger.LogInformation("Received PayOS webhook callback.");
        var rawPayload = payload.GetRawText();

        if (string.IsNullOrWhiteSpace(signature) && payload.TryGetProperty("signature", out var sigElem) && sigElem.ValueKind == JsonValueKind.String)
        {
            signature = sigElem.GetString();
        }

        // Parse orderCode, status, reference, amount, and description from PayOS webhook payload
        long orderCode = 0;
        bool isSuccess = true;
        string? providerEventId = null;
        string? description = null;
        decimal? amountPaid = null;

        try
        {
            if (payload.TryGetProperty("data", out var dataElem) && dataElem.ValueKind == JsonValueKind.Object)
            {
                if (dataElem.TryGetProperty("orderCode", out var codeElem) && codeElem.TryGetInt64(out var parsedCode))
                    orderCode = parsedCode;
                if (dataElem.TryGetProperty("reference", out var refElem) && refElem.ValueKind == JsonValueKind.String)
                    providerEventId = refElem.GetString();
                if (dataElem.TryGetProperty("description", out var descElem) && descElem.ValueKind == JsonValueKind.String)
                    description = descElem.GetString();
                if (dataElem.TryGetProperty("amount", out var amountElem) && amountElem.TryGetDecimal(out var parsedAmount))
                    amountPaid = parsedAmount;
            }
            else if (payload.TryGetProperty("orderCode", out var directCodeElem) && directCodeElem.TryGetInt64(out var parsedDirectCode))
            {
                orderCode = parsedDirectCode;
            }

            if (payload.TryGetProperty("success", out var successElem) &&
                (successElem.ValueKind == JsonValueKind.True || successElem.ValueKind == JsonValueKind.False))
            {
                isSuccess = successElem.GetBoolean();
            }

            if (payload.TryGetProperty("code", out var returnCodeElem) && returnCodeElem.ValueKind == JsonValueKind.String)
            {
                isSuccess = isSuccess && returnCodeElem.GetString() == "00";
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse webhook JSON fields.");
        }

        // PayOS sends a sample webhook (orderCode = 123, description = "VQRIO123") when verifying Webhook URL on my.payos.vn
        if (orderCode == 123 || string.Equals(description, "VQRIO123", StringComparison.OrdinalIgnoreCase))
        {
            if (_audit is not null) await _audit.WriteAsync(AuditLog.Create("PAYMENT_WEBHOOK_URL_VERIFIED", "Nhận yêu cầu kiểm tra URL webhook PayOS.", new { service = "PayOS", orderCode, outcome = "verification_only" }));
            _logger.LogInformation("PayOS webhook verification test payload received (orderCode=123). Returning 200 OK.");
            return Ok(new { Success = true, Message = "Webhook URL verified successfully." });
        }

        var isValid = await _paymentGateway.VerifyWebhookDataAsync(rawPayload, signature ?? string.Empty);
        if (!isValid)
        {
            if (_audit is not null) await _audit.WriteAsync(AuditLog.Create("PAYMENT_WEBHOOK_REJECTED", "Chữ ký webhook PayOS không hợp lệ.", new { service = "PayOS", orderCode, errorCode = "INVALID_SIGNATURE" }, SystemLogCategory.Security, SystemLogLevel.Warning));
            return BadRequest(new { Message = "Invalid webhook signature" });
        }

        if (orderCode > 0)
        {
            var command = new ProcessWebhookCommand(
                OrderCode: orderCode,
                IsSuccess: isSuccess,
                ProviderEventId: providerEventId,
                Payload: rawPayload,
                Signature: signature,
                AmountPaid: amountPaid
            );

            var result = await _processWebhookHandler.HandleAsync(command);
            if (result.IsFailure)
            {
                _logger.LogWarning("Webhook processing alert for OrderCode={OrderCode}: {Error}", orderCode, result.Error);
                return Ok(new { Success = false, Message = result.Error });
            }
        }

        return Ok(new { Success = true });
    }
}

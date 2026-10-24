using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Webhooks;

[ApiController]
[Route("api/webhooks/payos")]
public class PayOSWebhookController : ControllerBase
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ProcessWebhookHandler _processWebhookHandler;
    private readonly ILogger<PayOSWebhookController> _logger;

    public PayOSWebhookController(
        IPaymentGateway paymentGateway,
        ProcessWebhookHandler processWebhookHandler,
        ILogger<PayOSWebhookController> logger)
    {
        _paymentGateway = paymentGateway;
        _processWebhookHandler = processWebhookHandler;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> HandleWebhook([FromBody] JsonElement payload, [FromHeader(Name = "x-payos-signature")] string? signature)
    {
        _logger.LogInformation("Received PayOS webhook callback.");
        var rawPayload = payload.GetRawText();

        var isValid = await _paymentGateway.VerifyWebhookDataAsync(rawPayload, signature ?? string.Empty);
        if (!isValid)
        {
            return BadRequest(new { Message = "Invalid webhook signature" });
        }

        // Parse orderCode and status from payload if present
        long orderCode = 0;
        bool isSuccess = true;
        string? providerEventId = null;

        try
        {
            if (payload.TryGetProperty("data", out var dataElem))
            {
                if (dataElem.TryGetProperty("orderCode", out var codeElem))
                    orderCode = codeElem.GetInt64();
                if (dataElem.TryGetProperty("reference", out var refElem))
                    providerEventId = refElem.GetString();
            }
            else if (payload.TryGetProperty("orderCode", out var directCodeElem))
            {
                orderCode = directCodeElem.GetInt64();
            }

            if (payload.TryGetProperty("code", out var returnCodeElem))
            {
                isSuccess = returnCodeElem.GetString() == "00";
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse webhook JSON fields.");
        }

        if (orderCode > 0)
        {
            var command = new ProcessWebhookCommand(
                OrderCode: orderCode,
                IsSuccess: isSuccess,
                ProviderEventId: providerEventId,
                Payload: rawPayload,
                Signature: signature
            );

            var result = await _processWebhookHandler.HandleAsync(command);
            if (result.IsFailure)
            {
                _logger.LogWarning("Webhook processing failed: {Error}", result.Error);
                return BadRequest(new { Message = result.Error });
            }
        }

        return Ok(new { Success = true });
    }
}

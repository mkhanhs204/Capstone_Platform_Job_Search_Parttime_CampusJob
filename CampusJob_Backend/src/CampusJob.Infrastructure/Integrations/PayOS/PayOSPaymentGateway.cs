using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.ValueObjects;
using PayOS.Models.V2.PaymentRequests;
using PayOS.Models.Webhooks;

namespace CampusJob.Infrastructure.Integrations.PayOS;

public class PayOSPaymentGateway : IPaymentGateway
{
    private readonly global::PayOS.PayOSClient _payOSClient;

    public PayOSPaymentGateway(global::PayOS.PayOSClient payOSClient)
    {
        _payOSClient = payOSClient;
    }

    public async Task<PaymentLinkResult> CreatePaymentLinkAsync(
        long orderCode,
        Money amount,
        string description,
        string returnUrl,
        string cancelUrl,
        CancellationToken cancellationToken = default)
    {
        // PayOS limits transfer description to 25 characters
        var safeDescription = string.IsNullOrWhiteSpace(description)
            ? $"CJ {orderCode}"
            : (description.Length > 25 ? description[..25] : description);

        var paymentRequest = new CreatePaymentLinkRequest
        {
            OrderCode = orderCode,
            Amount = (long)amount.Amount,
            Description = safeDescription,
            CancelUrl = cancelUrl,
            ReturnUrl = returnUrl,
            Items = new List<PaymentLinkItem>
            {
                new PaymentLinkItem
                {
                    Name = string.IsNullOrWhiteSpace(description) ? safeDescription : description,
                    Quantity = 1,
                    Price = (long)amount.Amount
                }
            }
        };

        var result = await _payOSClient.PaymentRequests.CreateAsync(paymentRequest);

        return new PaymentLinkResult(
            CheckoutUrl: result.CheckoutUrl,
            OrderCode: result.OrderCode.ToString(),
            QrCode: result.QrCode
        );
    }

    public async Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature)
    {
        if (string.IsNullOrWhiteSpace(webhookPayload))
        {
            return false;
        }

        try
        {
            var webhook = JsonSerializer.Deserialize<Webhook>(
                webhookPayload,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (webhook is null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(webhook.Signature) && !string.IsNullOrWhiteSpace(signature))
            {
                webhook.Signature = signature;
            }

            var verifiedData = await _payOSClient.Webhooks.VerifyAsync(webhook);
            return verifiedData is not null;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> CancelPaymentLinkAsync(
        long orderCode,
        string? cancellationReason = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _payOSClient.PaymentRequests.CancelAsync(
                orderCode,
                string.IsNullOrWhiteSpace(cancellationReason) ? "Cancelled by user" : cancellationReason);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

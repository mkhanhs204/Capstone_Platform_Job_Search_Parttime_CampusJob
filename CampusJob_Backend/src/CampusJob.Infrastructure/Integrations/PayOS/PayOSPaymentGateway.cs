using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Infrastructure.Integrations.PayOS;

public class PayOSPaymentGateway : IPaymentGateway
{
    public Task<PaymentLinkResult> CreatePaymentLinkAsync(
        long orderCode,
        Money amount,
        string description,
        string returnUrl,
        string cancelUrl,
        CancellationToken cancellationToken = default)
    {
        // Placeholder implementation for PayOS payment link creation
        var checkoutUrl = $"https://pay.payos.vn/web/{orderCode}";
        var qrCode = $"vietqr://pay?orderCode={orderCode}&amount={amount.Amount}";
        return Task.FromResult(new PaymentLinkResult(checkoutUrl, orderCode.ToString(), qrCode));
    }

    public Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature)
    {
        // Placeholder signature verification
        return Task.FromResult(!string.IsNullOrEmpty(webhookPayload));
    }
}

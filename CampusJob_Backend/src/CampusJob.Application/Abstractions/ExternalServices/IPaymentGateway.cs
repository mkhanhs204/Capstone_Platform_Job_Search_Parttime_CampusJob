using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Abstractions.ExternalServices;

public record PaymentLinkResult(string CheckoutUrl, string OrderCode, string QrCode);

public interface IPaymentGateway
{
    Task<PaymentLinkResult> CreatePaymentLinkAsync(
        long orderCode,
        Money amount,
        string description,
        string returnUrl,
        string cancelUrl,
        CancellationToken cancellationToken = default);

    Task<bool> VerifyWebhookDataAsync(string webhookPayload, string signature);

    Task<bool> CancelPaymentLinkAsync(
        long orderCode,
        string? cancellationReason = null,
        CancellationToken cancellationToken = default) => Task.FromResult(true);
}

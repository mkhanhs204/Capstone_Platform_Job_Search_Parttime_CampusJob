using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using PayOS.Models.V2.PaymentRequests;
using PayOS.Models.Webhooks;

namespace CampusJob.Infrastructure.Integrations.PayOS;

public class PayOSPaymentGateway : IPaymentGateway
{
    private readonly global::PayOS.PayOSClient _payOSClient;
    private readonly string _checksumKey;

    public PayOSPaymentGateway(global::PayOS.PayOSClient payOSClient, IConfiguration? configuration = null)
    {
        _payOSClient = payOSClient;
        _checksumKey = configuration?["PayOS:ChecksumKey"]
            ?? configuration?["PAYOS_CHECKSUM_KEY"]
            ?? string.Empty;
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
            ExpiredAt = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds(),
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

        // 1. Direct HMAC-SHA256 verification on the raw 'data' JSON object per PayOS Webhook specification
        if (!string.IsNullOrWhiteSpace(_checksumKey) && !string.IsNullOrWhiteSpace(signature))
        {
            try
            {
                using var doc = JsonDocument.Parse(webhookPayload);
                if (doc.RootElement.TryGetProperty("data", out var dataElem) && dataElem.ValueKind == JsonValueKind.Object)
                {
                    var sortedProps = new SortedDictionary<string, string>(StringComparer.Ordinal);
                    foreach (var prop in dataElem.EnumerateObject())
                    {
                        var val = prop.Value.ValueKind switch
                        {
                            JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                            JsonValueKind.String => prop.Value.GetString() is "null" or "undefined" or null ? string.Empty : prop.Value.GetString()!,
                            JsonValueKind.True => "true",
                            JsonValueKind.False => "false",
                            _ => prop.Value.GetRawText()
                        };
                        sortedProps[prop.Name] = val;
                    }

                    var queryString = string.Join("&", sortedProps.Select(kv => $"{kv.Key}={kv.Value}"));
                    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_checksumKey));
                    var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(queryString));
                    var computedSignature = Convert.ToHexString(hashBytes).ToLowerInvariant();

                    if (string.Equals(computedSignature, signature.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Fall through to SDK verification
            }
        }

        // 2. Fallback to PayOS SDK verification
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

    public async Task<ProviderPaymentStatusResult?> GetPaymentLinkStatusAsync(
        long orderCode,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var paymentLink = await _payOSClient.PaymentRequests.GetAsync(orderCode);
            if (paymentLink is null)
            {
                return null;
            }

            var statusStr = paymentLink.Status.ToString().ToUpperInvariant();
            var referenceId = paymentLink.Transactions?.FirstOrDefault()?.Reference;
            var rawJson = JsonSerializer.Serialize(paymentLink);

            return new ProviderPaymentStatusResult(
                Status: statusStr,
                AmountPaid: paymentLink.AmountPaid,
                ReferenceId: referenceId,
                RawPayload: rawJson);
        }
        catch
        {
            return null;
        }
    }
}

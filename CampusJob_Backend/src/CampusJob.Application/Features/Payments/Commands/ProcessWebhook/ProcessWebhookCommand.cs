namespace CampusJob.Application.Features.Payments.Commands.ProcessWebhook;

public record ProcessWebhookCommand(
    long OrderCode,
    bool IsSuccess = true,
    string? ProviderEventId = null,
    string? Payload = null,
    string? Signature = null,
    decimal? AmountPaid = null
);

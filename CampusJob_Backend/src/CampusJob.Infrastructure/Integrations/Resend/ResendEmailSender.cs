using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Logging;
namespace CampusJob.Infrastructure.Integrations.Resend;

public class ResendEmailSender : IEmailSender
{

    private readonly ILogger<ResendEmailSender> _logger;
    public ResendEmailSender(ILogger<ResendEmailSender> logger)
    {
        _logger = logger;
    }
    public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("📧 [DEV EMAIL] To: {To} | Subject: {Subject} | Body: {Body}", to, subject, htmlBody);

        return Task.CompletedTask;
    }
}

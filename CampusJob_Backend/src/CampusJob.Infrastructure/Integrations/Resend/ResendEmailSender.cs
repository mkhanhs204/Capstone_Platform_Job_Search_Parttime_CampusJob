using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Infrastructure.Integrations.Resend;

public class ResendEmailSender : IEmailSender
{
    public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        // Placeholder for Resend Email API client
        return Task.CompletedTask;
    }
}

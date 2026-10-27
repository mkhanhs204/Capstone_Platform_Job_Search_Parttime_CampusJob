namespace CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;

public record DeductPostingQuotaCommand(
    long JobId,
    bool IsUrgent = false
);

namespace CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;

public record DeductPostingQuotaCommand(
    string RecruiterId,
    long JobId,
    bool IsUrgent = false
);

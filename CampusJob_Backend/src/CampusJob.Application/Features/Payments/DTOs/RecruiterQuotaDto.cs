namespace CampusJob.Application.Features.Payments.DTOs;

public record RecruiterQuotaDto(
    string RecruiterId,
    int NormalPostsRemaining,
    int UrgentPostsRemaining
);

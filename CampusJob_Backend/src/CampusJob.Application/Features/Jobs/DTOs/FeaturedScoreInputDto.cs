using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs.DTOs;

public sealed record FeaturedScoreInputDto(
    long JobId,
    bool Urgent,
    DateTime CreatedAtUtc,
    int ValidApplicationCount,
    int SaveCount,
    int ViewCount,
    bool HasAvailableShift,
    bool RecruiterIsVerified,
    int ConfirmedReportCount,
    int PendingReportCount)
{
    public FeaturedJobScoringInput ToScoringInput() => new(
        Urgent,
        CreatedAtUtc,
        ValidApplicationCount,
        SaveCount,
        ViewCount,
        HasAvailableShift,
        RecruiterIsVerified,
        ConfirmedReportCount,
        PendingReportCount);
}

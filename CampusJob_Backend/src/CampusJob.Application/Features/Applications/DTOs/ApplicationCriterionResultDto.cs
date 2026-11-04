using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public sealed record ApplicationCriterionResultDto(
    long CriterionId,
    string CriterionName,
    CriteriaMatchStatus MatchStatus,
    DateTime EvaluatedAtUtc);

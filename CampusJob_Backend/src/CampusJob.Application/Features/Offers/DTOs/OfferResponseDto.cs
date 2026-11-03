using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Offers.DTOs;

public sealed record ConfirmJobOfferRequest(string ImpactVersion);
public sealed record OfferResponseDto(long ApplicationId, ApplicationStatus Status, DateTime? RespondedAtUtc,
    DateTime? ConfirmedAtUtc, bool IsReplay, IReadOnlyList<long> AffectedApplicationIds);

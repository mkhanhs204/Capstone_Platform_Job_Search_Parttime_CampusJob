using CampusJob.Domain.Enums;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Offers.DTOs;

public sealed record OfferConflictItemDto(long ApplicationId, long JobId, long? JobTimeSlotId,
    string JobTitle, string CompanyName, DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime,
    ApplicationStatus Status, ApplicationStatus? ResultingStatus) : ApplicationWorkDetailsDto;
public sealed record OfferImpactDto(string ImpactVersion, IReadOnlyList<OfferConflictItemDto> AffectedApplications,
    IReadOnlyList<OfferConflictItemDto> BlockingConfirmedApplications);
public sealed record OfferDetailDto(long ApplicationId, long JobId, long? JobTimeSlotId, string JobTitle,
    string CompanyName, string Address, DateOnly WorkDate, TimeSpan StartTime, TimeSpan EndTime,
    ApplicationStatus Status, DateTime? EffectiveDeadlineUtc, DateTime ServerTimeUtc,
    bool HasValidOfferTerms, bool IsExpired, bool CanConfirm, bool CanDecline, OfferImpactDto Impact,
    string? ConfirmBlockedReason = null, DateTime? RecruitmentExpiresAtUtc = null) : ApplicationWorkDetailsDto;

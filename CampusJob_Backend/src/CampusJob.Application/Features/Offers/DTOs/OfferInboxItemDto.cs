using CampusJob.Domain.Enums;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Offers.DTOs;

// Action flags are read-time hints. Mutation handlers must revalidate under transaction locks.
public sealed record OfferInboxItemDto(
    long ApplicationId,
    long JobId,
    long? JobTimeSlotId,
    string JobTitle,
    string RecruiterId,
    string CompanyName,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal? Salary,
    ApplicationStatus Status,
    DateTime? OfferedAtUtc,
    DateTime? OfferExpiresAtUtc,
    DateTime? EffectiveDeadlineUtc,
    DateTime? RespondedAtUtc,
    DateTime? ConfirmedAtUtc,
    bool HasValidOfferTerms,
    bool IsExpired,
    bool HasConfirmedShiftConflict,
    bool CanConfirm,
    bool CanDecline,
    string? CompanyLogoUrl = null,
    string? Address = null,
    string? ConfirmBlockedReason = null,
    DateTime? RecruitmentExpiresAtUtc = null,
    DateTime? ServerTimeUtc = null) : ApplicationWorkDetailsDto;

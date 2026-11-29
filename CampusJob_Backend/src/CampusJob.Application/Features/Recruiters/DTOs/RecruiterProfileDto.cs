namespace CampusJob.Application.Features.Recruiters.DTOs;

public record RecruiterProfileDto(
    string Id,
    string CompanyName,
    string? CompanyAddress,
    string? Description,
    string? LogoUrl,
    string? WebsiteUrl,
    bool IsVerified,
    string? CitizenIdMasked,
    string? VerifiedFullName,
    DateOnly? CccdExpiryDate,
    DateTime? VerifiedAtUtc,
    DateTime? PrivacyConsentAtUtc,
    string? EmployerType = null,
    string VerificationStatus = "UNVERIFIED",
    string? VerifiedEmployerType = null,
    string? VerifiedBadgeLabel = null,
    string? VerifiedTaxCode = null,
    string? ContactPhone = null,
    string? ContactEmail = null,
    bool HasContactMethod = false,
    double? Latitude = null,
    double? Longitude = null
);

public record RecruiterEkycVerificationResultDto(
    bool IsVerified,
    string Message,
    string? CitizenIdMasked,
    string? VerifiedFullName,
    DateOnly? CccdExpiryDate,
    DateTime? VerifiedAtUtc,
    DateTime? PrivacyConsentAtUtc,
    string? EmployerType = null,
    string VerificationStatus = "UNVERIFIED",
    string? VerifiedEmployerType = null,
    string? VerifiedBadgeLabel = null,
    string? VerifiedTaxCode = null
);

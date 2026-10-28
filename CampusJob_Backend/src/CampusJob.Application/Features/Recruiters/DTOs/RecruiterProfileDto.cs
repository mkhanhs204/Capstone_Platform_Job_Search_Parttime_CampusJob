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
    decimal? FaceMatchScore,
    DateTime? VerifiedAtUtc,
    DateTime? PrivacyConsentAtUtc
);

public record RecruiterEkycVerificationResultDto(
    bool IsVerified,
    string Message,
    string? CitizenIdMasked,
    string? VerifiedFullName,
    DateOnly? CccdExpiryDate,
    decimal? FaceMatchScore,
    DateTime? VerifiedAtUtc,
    DateTime? PrivacyConsentAtUtc
);

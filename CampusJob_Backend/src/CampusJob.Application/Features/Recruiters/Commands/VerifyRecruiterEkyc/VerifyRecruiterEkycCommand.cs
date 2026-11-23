namespace CampusJob.Application.Features.Recruiters.Commands.VerifyRecruiterEkyc;

public record VerifyRecruiterEkycCommand(
    Stream? CardImageStream,
    string? CardImageFileName,
    Stream? SelfieImageStream,
    string? SelfieImageFileName,
    bool AgreePrivacyPolicy,
    string? DeclaredIdNumber = null,
    string? DeclaredFullName = null,
    string? DeclaredDateOfBirth = null,
    string? DeclaredGender = null,
    string? DeclaredExpiryDate = null,
    string? QrRawPayload = null
);
